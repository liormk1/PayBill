# Working on PayBill

Start at [the SRS index](docs/README.md). Open the documents linked for the component you are changing, including the relevant acceptance criteria.

- Keep payment rules in Domain and orchestration in Application. Shared code belongs with the concern it implements. Wire infrastructure at each host through DI.
- Keep the three assignment endpoints available through the Gateway. For changes to an API, update its contract, generated client types and relevant integration checks together.
- Update the requirement and its linked acceptance check when behavior changes. Record a change to a committed architecture choice in an ADR.
- Exercise payment failures and concurrent requests against the real PostgreSQL test engine. Use synthetic data and preserve the real work and AI session history.
- See [AI working practices](docs/delivery/ai-workflow.md) for the approved scope of each skill.
