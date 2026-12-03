#!/usr/bin/env bash
set -euo pipefail

root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
database="$root/backend/database/knowledge"
image='pgvector/pgvector:0.8.7-pg18@sha256:38681dc6eaf55308e2a4c6de392d131652dcfac70e1263e35cd9b5ea3fe39782'
# Default: network-isolated SQL checks. Optional .NET tests require a loopback port.
network=(--network none)
if [ "$#" -gt 0 ]; then
    if [ "$1" != "--" ] || [ "$#" -lt 2 ]; then
        echo 'Usage: verify_knowledge_database.sh [-- command args...]' >&2
        exit 1
    fi
    shift
    network=(--publish 127.0.0.1::5432)
fi
export POSTGRES_PASSWORD="$(openssl rand -hex 24)"
container="$(docker run --detach "${network[@]}" \
    --env POSTGRES_DB=portfolio_knowledge --env POSTGRES_PASSWORD "$image")"
unset POSTGRES_PASSWORD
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
run_sql "$database/003_lexical_index.sql"
# Reapplying must not recreate or erase existing data.
run_sql "$database/001_documents.sql"
run_sql "$database/002_embeddings.sql"
run_sql "$database/003_lexical_index.sql"
run_sql "$database/tests/verify.sql"
# Verify the clean installation path independently of the seeded upgrade.
docker exec "$container" createdb -U postgres portfolio_knowledge_clean
for migration in "$database"/00*.sql; do
    docker exec -i "$container" psql -X -U postgres -d portfolio_knowledge_clean -v ON_ERROR_STOP=1 < "$migration"
done
docker exec "$container" psql -X -U postgres -d portfolio_knowledge_clean -v ON_ERROR_STOP=1 -c \
    "DO \$\$ BEGIN IF (SELECT count(*) FROM knowledge.schema_migrations) <> 3 OR EXISTS (SELECT 1 FROM knowledge.published_chunks) THEN RAISE EXCEPTION 'Clean install failed'; END IF; END \$\$;"

if [ "$#" -gt 0 ]; then
    operator_password="$(openssl rand -hex 24)"
    reader_password="$(openssl rand -hex 24)"
    docker exec -i "$container" psql -X -U postgres -d portfolio_knowledge_clean -v ON_ERROR_STOP=1 \
        -v operator_password="$operator_password" -v reader_password="$reader_password" <<'SQL'
CREATE ROLE knowledge_test_operator LOGIN PASSWORD :'operator_password';
CREATE ROLE knowledge_test_public LOGIN PASSWORD :'reader_password';
REVOKE CONNECT ON DATABASE portfolio_knowledge_clean FROM PUBLIC;
GRANT CONNECT ON DATABASE portfolio_knowledge_clean TO knowledge_test_operator, knowledge_test_public;
GRANT USAGE ON SCHEMA knowledge TO knowledge_test_operator, knowledge_test_public;
GRANT SELECT, INSERT, UPDATE ON knowledge.documents, knowledge.revisions TO knowledge_test_operator;
GRANT SELECT, INSERT ON knowledge.chunks TO knowledge_test_operator;
GRANT SELECT ON knowledge.published_chunks, knowledge.published_embeddings TO knowledge_test_public;
SQL
    binding="$(docker port "$container" 5432/tcp)"
    port="${binding##*:}"
    export KNOWLEDGE_TEST_OPERATOR="Host=127.0.0.1;Port=$port;Database=portfolio_knowledge_clean;Username=knowledge_test_operator;Password=$operator_password;Timeout=5;Command Timeout=5"
    export KNOWLEDGE_TEST_READER="Host=127.0.0.1;Port=$port;Database=portfolio_knowledge_clean;Username=knowledge_test_public;Password=$reader_password;Timeout=5;Command Timeout=5"
    "$@"
fi
