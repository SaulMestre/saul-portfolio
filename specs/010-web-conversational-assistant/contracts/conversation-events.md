# Conversation Decision Events

This proposed public event contract reports observed policy and retrieval outcomes. It is not a reasoning trace.

| Event type | Status values | Meaning |
|---|---|---|
| `scope` | `in_scope`, `out_of_scope`, `restricted` | The server's public outcome category for the visitor request. |
| `knowledge` | `supported`, `insufficient`, `unavailable` | Whether published evidence was available and used. |
| `response` | `completed`, `cancelled`, `unavailable` | Whether a bounded response completed. |

Events contain no free-form explanation, private topic taxonomy, hidden prompt, retrieved content, provider payload or confidence score. A `supported` event is emitted only after the server validates at least one source ID against the evidence included in the current request. The UI localizes the event status and does not infer a different outcome from model prose.
