# Fork Notice

This repository is a fork of [community-outpost/GenHub](https://github.com/community-outpost/GenHub).

The original project and this fork are licensed under the **GNU General Public License v3.0**.
The original license and copyright notices are retained in this repository. See [LICENSE](LICENSE)
for the full license text. Modifications made in this fork are distributed under the same license.

## Remotes

- `origin` — this fork, used for normal development and pushing changes
- `upstream` — the original project, used only for fetching upstream updates

## Syncing upstream updates

The feature branches in this fork are kept based on the upstream `development` branch.
Fetch upstream changes and merge them into the current work branch without rewriting fork history:

```powershell
git status --short
git fetch upstream --prune
git merge upstream/development
```

Resolve any conflicts, run the relevant build/tests, commit the result, and push to `origin`.
Do not push to `upstream`.
