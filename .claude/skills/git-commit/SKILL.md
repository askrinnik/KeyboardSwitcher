---
name: git-commit
description: Commit message and branch rules of this repository. Use for every commit, squash merge message and pull request title. Case 1 is work for a GitHub issue, case 2 is a change without an issue.
---

# git-commit

Write all text in English. Commit only with the owner's go-ahead or inside the autonomous workflow of `AGENTS.md`.

## Case 1: the change belongs to an issue

Work on the branch `<n>-<slug>`, for example `42-export-orders`. Never commit issue work directly to `main`.

```
#<n> <exact issue title>

- <first change>
- <second change>
```

- Line 1: `#`, the issue number, a space and the exact title from `gh issue view <n> --json title --jq .title`.
  It is the same on every commit of the branch.
- Line 2 is blank.
- From line 3: one change per line, `- ` and an imperative verb ("Add", "Fix", "Update", "Remove"), no blank lines
  between them.

## Case 2: the change has no issue

This is the only format for a direct commit to `main`, for example a cosmetic fix. The message starts with the changes
at once, without a header:

```
- Fix a typo in the README
- Update .gitignore for editor files
```

## Both cases

- No trailers or signatures: no `Co-Authored-By`, `Signed-off-by` or "Generated with".
- Describe what changed, not how the work went. Do not mention private details of the computer or the owner.
- Review `git status --short` and stage the intended files by name.
- Pass the message with `git commit -F <file>` or a here-document. Several `-m` options break the list.
- Compare `git log -1 --format=%B` with the format. Fix a wrong message with `git commit --amend` before the push.

## Pull request and squash merge

- The pull request title is line 1 of case 1. The description says what and why, what needs attention, how it was
  verified, and holds `Closes #<n>`.
- Pass the same message to the squash merge, otherwise GitHub writes its own:
  `gh pr merge <pr> --auto --squash --subject "<line 1>" --body-file <file with the change list>`.
