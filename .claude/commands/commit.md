Commit the current changes to git.

1. Run `git status` and `git diff` in parallel to understand what changed.
2. Run `git log --oneline -5` to understand the commit message style.
3. Draft a concise commit message based on the changes (1–2 sentences, focus on "why" not "what").
4. Stage only the changed files (do not use `git add -A` or `git add .`).
5. Create the commit via HEREDOC with `Co-Authored-By: Claude Sonnet 4.6 <noreply@anthropic.com>`.
6. Show the result of `git status` after the commit.
