# Part B · Architecture and pilot

## B1 · Architecture decision

```mermaid
flowchart LR
    Mobile & Web & Branch --> Gateway
    Provider -->|Verified callback route| Gateway
    Gateway --> Payments & Webhooks & Operations
    Webhooks -->|Authenticated event| Payments
    Operations -->|Operator command| Payments
    Operations -->|Read-only role| DB[(PostgreSQL)]
    Payments -->|Payment and audit| DB
    Payments --> Provider
    Payments -->|Reads and writes now| Core[Legacy gateway]
    Payments -.->|Reads in 6–9 months| ReadModel[Read-optimized store]
    DB -.->|Transactional Outbox| Broker[Broker and workers]
```

Start with the legacy gateway. Put reads and writes behind separate interfaces and keep payment state transitions inside Payments. Bound read retries and preserve an uncertain write result for reconciliation. The initial adapter work is estimated at 3–5 developer days after contracts and failure fixtures arrive. Moving reads later is another estimated 3–5 days for the adapter, contract tests, comparison and staged configuration change. Writes stay on the gateway. Waiting 6–9 months would miss the ten-week pilot. The sizing assumes usable interfaces and representative test data.

Checkout resumes from an authenticated read of the customer's latest payment. The same read supports a new tab and does not initiate a charge. [Checkout requirements](../frontend/experience.md#ux-04)

## B2 · Ten-week pilot

| Weeks | Work and dependencies |
|---|---|
| 1–2 | Product confirms what can be paid and what “pending” means by week 1. UX supplies the mobile flow and error states by week 1. Core supplies read/write contracts, idempotency and timeout examples by week 2. Identity supplies claims and operator roles by week 2. Platform and DevOps deliver CI, test environments, secrets and callback ingress by week 2. |
| 3–6 | I implement payment state transitions and reservation. Developer 1 implements provider and webhook integration. Developer 2 owns the core adapter and operations path. Developer 3 owns the client and collaborates with UX. QA builds a failure matrix early and runs it alongside integration. |
| 7–10 | Exercise duplicate and reordered delivery, ambiguous core writes, throughput and operational recovery. Week 9 is the readiness review with Product, Operations and QA. At week 10 open the pilot with an agreed traffic limit and a way to pause intake while completing in-flight payments. |

| Risk | Response |
|---|---|
| Double charge | Atomic bill reservation, intent-level idempotency and a test with genuine concurrent requests. |
| Core commits before a timeout | Stable operation reference, a visible pending state and a reconciliation procedure. |
| Integration slips | Time-box contract agreement, implement against fixtures and verify real integration as soon as the environment opens. |
