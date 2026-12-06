# Git and independent review

The public repository is [SimpluTech/GeoPortal](https://github.com/SimpluTech/GeoPortal). Its SSH remote is `git@github-simplutech:SimpluTech/GeoPortal.git`. Keep the configured SimpluTech identity and preserve existing commit attribution. For authorised GitHub CLI operations, use the dedicated SimpluTech configuration with `GH_CONFIG_DIR="$HOME/.config/gh-simplutech"`. Use only SimpluTech authentication for GeoPortal.

From the repository root, inspect the branch, revision, tags and status before editing.

```bash
git status --short --branch
git rev-parse --short HEAD
git tag --list
git branch --list migration/wsl-postgis
```

Check identity presence with `git config --get user.name >/dev/null` and `git config --get user.email >/dev/null`. Keep identity configuration unchanged unless the owner requests a change. Create or switch branches within the authorised scope. The foundation uses `migration/wsl-postgis` from `064dfc6`.

Before review, run `git diff --check`, inspect `git diff --stat` and use `git ls-files --others --exclude-standard` to account for new files. Include verification results and limitations in the local review package. Keep archives in ignored `.review/` and use an explicit file list to exclude credentials, binaries, backups and runtime data.

After independent review and explicit approval, commit and publish the approved branch and open the pull request as authorised. Include milestone scope, acceptance criteria evidence, known issues and follow-up owners. Obtain separate approval for merge and release actions. Follow the [historical tag record](../publication/v0.1-tag-verification.md) for the separately authorised M0.5B restoration.


## Protected master

Open approved changes from a feature branch and wait for `verify` from GitHub Actions (`github-actions`, app ID 15368). The workflow runs on PRs before merge and on pushes to master after merge. If master advances, bring it into the feature branch and verify the new state. The owner can merge their own PR after the project approval gate. GitHub requires zero approving reviews. Administrator enforcement is on and bypass, force pushes and deletion are disabled. Normal merge commits remain available.

If the check is pending or fails, inspect the exact PR head and run. Update a stale branch or rerun a transient failure. For a permanently unavailable or renamed check, obtain owner approval for a targeted rule edit, confirm a recent successful check from the intended app, and read back the rule before reconsidering the PR. Do not disable protection to clear a failing check.
