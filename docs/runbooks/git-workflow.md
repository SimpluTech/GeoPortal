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
