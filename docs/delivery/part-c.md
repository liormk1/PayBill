# Part C · AI use

Codex was used to turn the assignment into an SRS, review domain boundaries, scaffold services and troubleshoot test runs. The [AI working notes](ai-workflow.md) list the planned skills and what each is intended to cover. The visible conversation is included under [AI sessions](../../ai-sessions/README.md).

I challenged the first concurrency check because sending both requests asynchronously did not prove that they reached the reservation together. I asked Codex to hold both requests at the PostgreSQL insert and release them only when both were waiting. Codex implemented and ran the check for a shared idempotency key and for distinct keys. Both cases produced one reservation and one call to the demo provider.

1. Use synthetic data and give the tool the relevant SRS rules and an acceptance case.
2. Verify suggestions against the actual toolchain and a repeatable test. The author owns the decision and should be able to explain it.
3. Preserve the real prompts and responses. Review the source of external skills and keep secrets out of transcripts and artifacts.
