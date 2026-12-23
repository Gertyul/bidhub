# 0004. Pull request checks

Date: 2026-12-23. Status: accepted.

## Decisions

**One required check, `ci`.** It depends on every other job and passes only if each of them succeeded. A skipped or cancelled job counts as a failure, because GitHub would otherwise treat a skipped required check as passed. New jobs are added to its `needs` list, and the branch rule does not change.

**The workflow also runs on `main`.** Pull requests can read caches created on `main` but not those of other pull requests, and CodeQL needs results for `main` to compare with.

**Minimal permissions.** The workflow has none by default, and each job asks for what it needs. Only `codeql` can write, and only security events. The checkout token is not kept on disk.

**Actions are pinned by commit SHA, the gitleaks image by digest.** A tag can be moved to different code. The version is written next to the SHA as a comment, which is the only exception to the rule against comments: without it nobody can tell which version is used, and Dependabot updates both together.

**Few third-party actions.** Images are built with `docker compose build`, the same command developers use, and gitleaks runs from its official image. The gitleaks version is updated by hand, because Dependabot does not read images in `run` steps.

**Comments are found by a unit test that uses Roslyn.** A text search confuses comments with strings such as `"//evil.test"`. The test parses C# and MSBuild files, skips `Migrations`, and runs locally with `dotnet test`. `Microsoft.CodeAnalysis.CSharp` stays at the version required by EF Core Design, so Dependabot ignores it and it is raised together with EF Core.

**Vulnerable packages fail the restore.** NuGet Audit is part of the SDK and covers transitive packages. Warnings are errors in this repository, so an advisory of any severity stops the build.

**CodeQL blocks on errors and on a security severity of 7.0 or higher.** The analysis itself succeeds even when it finds problems, so a separate step reads the results. Lower findings are visible in the Security tab.

**Database images are not updated by Dependabot.** Their versions are listed in both `docker-compose.yml` and `StoresFixture`, and Dependabot would change only the first.

## Consequences

- A new advisory for a package already in use fails every pull request until the package is updated.
- A false CodeQL alert has to be excluded in the CodeQL configuration. Dismissing it on GitHub does not unblock `ci`.
- Comments in YAML files and the Dockerfile are not checked.
- Code disabled by `#if` is not searched for comments.
