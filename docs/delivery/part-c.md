# Part C · AI use

Codex was used to turn the assignment into an SRS, review domain boundaries, scaffold services and troubleshoot test runs. The [AI working notes](ai-workflow.md) list the planned skills and what each is intended to cover. The visible conversation is included under [AI sessions](../../ai-sessions/README.md).

One concrete correction occurred during OpenAPI type generation. Installing the generator into the Next.js project failed because its declared TypeScript peer range was 5.x, while the app was pinned to 6.0.3. I kept the app compiler and moved generation to a separate package with its own compatible version and lockfile. I regenerated from the running API and checked that the result included the required idempotency header.

1. Use synthetic data and give the tool the relevant SRS rules and an acceptance case.
2. Verify suggestions against the actual toolchain and a repeatable test. The author owns the decision and should be able to explain it.
3. Preserve the real prompts and responses. Review the source of external skills and keep secrets out of transcripts and artifacts.
