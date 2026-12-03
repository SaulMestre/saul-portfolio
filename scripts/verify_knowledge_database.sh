#!/usr/bin/env bash
set -euo pipefail

root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
database="$root/backend/database/knowledge"
image='pgvector/pgvector:0.8.7-pg17@sha256:b513c48566e4777cd3370451400000c78eda6a08131d68f4c31d4a76f27bd8fd'
# Disposable test server only: no exposed ports, network, host mounts or real data.
container="$(docker run --detach --network none \
    --env POSTGRES_DB=portfolio_knowledge --env POSTGRES_HOST_AUTH_METHOD=trust "$image")"
cleanup() {
    local status=$?
    if [ "$status" -ne 0 ]; then
        docker logs "$container" || true
    fi
    docker rm -fv "$container" >/dev/null || true
    return "$status"
}
trap cleanup EXIT

ready=false
for attempt in $(seq 1 60); do
    if docker exec "$container" pg_isready -h 127.0.0.1 -U postgres -d portfolio_knowledge; then
        ready=true
        break
    fi
    sleep 1
done
if [ "$ready" != true ]; then
    echo 'Disposable knowledge database did not become ready' >&2
    exit 1
fi

run_sql() {
    docker exec -i "$container" psql -X -U postgres -d portfolio_knowledge -v ON_ERROR_STOP=1 < "$1"
}

run_sql "$database/001_documents.sql"
run_sql "$database/tests/seed.sql"
run_sql "$database/002_embeddings.sql"
# Reapplying must not recreate or erase existing data.
run_sql "$database/001_documents.sql"
run_sql "$database/002_embeddings.sql"
run_sql "$database/tests/verify.sql"
# Verify the clean installation path independently of the seeded upgrade.
docker exec "$container" createdb -U postgres portfolio_knowledge_clean
for migration in "$database"/00*.sql; do
    docker exec -i "$container" psql -X -U postgres -d portfolio_knowledge_clean -v ON_ERROR_STOP=1 < "$migration"
done
docker exec "$container" psql -X -U postgres -d portfolio_knowledge_clean -v ON_ERROR_STOP=1 -c \
    "DO \$\$ BEGIN IF (SELECT count(*) FROM knowledge.schema_migrations) <> 2 OR EXISTS (SELECT 1 FROM knowledge.published_chunks) THEN RAISE EXCEPTION 'Clean install failed'; END IF; END \$\$;"
