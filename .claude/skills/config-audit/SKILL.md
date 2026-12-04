---
name: config-audit
description: Audit the agent config (CLAUDE.md files, /next skill, code-reviewer) against the repo and report stale or conflicting lines. Use only when the user runs /config-audit.
---

# Config audit

Read-only until the user picks rows.

## 1. Audit
Files: CLAUDE.md, SECURITY.md, .claude/rules/**, .claude/settings.json, .claude/skills/next/SKILL.md,
.claude/agents/code-reviewer.md.

- Find the last audit: `git log -1 -i --grep="sync agent config with code" --format=%H`.
  If found, verify only claims that mention paths in `git diff --stat <hash>..HEAD`; otherwise use
  `git diff --stat HEAD~20..HEAD`.
- Verify every concrete claim (paths, file/class/function names, routes, commands, flags, known exceptions,
  counts) with Grep/Glob. Open a source file only if a claim cannot be checked otherwise.
- Issue references (`#n`): fetch once with `gh issue list --state all --limit 200 --json number,state,title` and
  look each number up there; a missing or closed issue is stale.
  Old task IDs (letter + number) and `phase:*` labels are stale: issues are referenced by number, labels are `area:*`.
- These files are committed to a public repo: flag any exploitable detail of an open weakness in them. Never quote
  `planning/security.md` in the report.
- Do not run builds or tests.
- Across these files, look for contradictions, the same rule stated twice, and lines that will go stale
  without adding value.
- "Low-value" means lists that only describe current usage (who uses what). Rules and warnings about
  security, permissions or data visibility are never low-value, even if they name files.

## 2. Report
Table: file:line | problem | evidence (Grep/Glob result or file:line) | proposed text.
Up to 3 rows, most urgent first; fewer is fine. If nothing qualifies, reply only 'No issues found.'
Never add a row without evidence. Stop and wait.

## 3. Apply (only after the user picks rows)
- Apply only the picked rows, exactly as approved. The user approves each config edit when prompted;
  never add a permission rule to skip that.
- Commit only the touched config files with the subject "chore(config): sync agent config with code". Do not push.