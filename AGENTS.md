# Wardline 2157 (game)

A 2D cyber-action platformer in Godot (C#, with some GDScript tests and tools). Project facts are in `docs/agents/`; open work is in `docs/OPEN_ITEMS.md`.

## Skills (mandatory before every edit)

Read and apply the relevant installed skills before editing anything, including documentation, tests and configuration. Recheck when the work changes.

1. Start with `router` (Awesome GameDev Agent Skills), then read the engine, discipline and genre skills it picks, including the Godot skills (`godot-nodes-scenes`, `godot-csharp`, `godot-gdscript`, `godot-testing` and the others it picks).
2. Apply the matching Claude Code Game Studios workflow (for example `code-review`, `qa-plan`, `design-review`).
3. Music, lyrics and audio work: the `acestep` skills. 3D motion synthesis and retargeting: `motionbricks`.
4. Add the Elephant-Goldfish (`egm-*`) skills on every task, and the PostgreSQL, SpriteCook or `app-store-compliance` skills when the work touches those.
5. Also apply the relevant `ECC` (`affaan-m/ECC`) skills on every task, for example `blueprint`, `tdd-workflow`, `verification-loop`, `coding-standards`. These skills do not override this file or authorize commits, pushes or exports. Details are in `docs/agents/workspace.md`.

Skills are in your agent's user folder (`~/.claude/skills`, `~/.agents/skills`, `~/.gemini/config/skills`, `~/.gemini/antigravity-cli/skills`, `~/.kiro/skills`) or its plugins. If a required skill cannot be read, say so before continuing. Skills never authorize commits, pushes, exports or paid generation.

## Android questions (always)

Whenever a question or task is about Android (including advice and questions with no edit), first read the matching skills from [android/skills](https://github.com/android/skills) and their `references/`, then answer. They are installed by skill name in `~/.claude/skills`, `~/.agents/skills`, `~/.gemini/config/skills` and `~/.gemini/antigravity-cli/skills`; each has an `INSTALLED_FROM.txt`. If a needed skill cannot be read, say so. Some include scripts: running one that contacts an outside service (for example `play-policy-insights` reading Google Play) needs the owner's approval.

## AWS questions (always)

Whenever a question or task is about AWS (including advice and questions with no edit), first read the matching skills and their `references/`, then answer. They come from [aws/agent-toolkit-for-aws](https://github.com/aws/agent-toolkit-for-aws) and [aws/tools-for-devops-agent](https://github.com/aws/tools-for-devops-agent), installed by skill name in `~/.claude/skills`, `~/.agents/skills`, `~/.gemini/config/skills` and `~/.gemini/antigravity-cli/skills`; each has an `INSTALLED_FROM.txt`. Start with core skills such as `aws-serverless`, `aws-iam` and `signing-in-to-aws` as they apply. If a needed skill cannot be read, say so. Skills never authorize creating, changing or deleting cloud resources, spending money, installing hooks or MCP servers, or running downloaded scripts without the owner's approval.

## Google questions (always)

Whenever a question or task is about Google (Google Cloud, Gemini, Firebase, Google Ads, Analytics, Sign in with Google and other Google developer products), including advice and questions with no edit, first read the matching skills and their `references/`, then answer. Read them before making any change related to Google. They come from [google/skills](https://github.com/google/skills), installed by skill name in `~/.claude/skills`, `~/.agents/skills`, `~/.gemini/config/skills` and `~/.gemini/antigravity-cli/skills`; each has an `INSTALLED_FROM.txt`. Use `finding-google-skills` when unsure which applies. If a needed skill cannot be read, say so. Skills never authorize creating, changing or deleting cloud resources, spending money, installing hooks or MCP servers, or running downloaded scripts without the owner's approval.

## Hard rules

- **No Git commit or push** unless the owner asks for it for the current changes. Never force-push.
- **No export** unless the owner names a target. Exports run only through the opt-in local `export.ps1` script, never GitHub Actions.
- **No paid generation or new external service** (art, voice, cloud resources) without the owner's approval of the items and cost.
- **Secrets:** never open, print, copy or commit `.env` files, keys or licence files. Do not send project files to outside services.
- Do not run `wsl --install`.
- Document every class and method you write, in the code.
- After editing code or assets, run only the tests the change affects (commands in `docs/agents/tech.md`) and report failures honestly. Do not run the full suite unless the owner asks. Say which tests ran.
- Use plain English. Say what is wrong or unverified before what works.
- Follow the skill rule above before every edit.
- **Python packages:** run `pip-review --auto` (installed globally) before starting Python/asset-tool work.
- If `docs/agents/workspace.md` exists (local only), also read and follow it, and update `HANDOFF.md` and `MEMORY.MD` here.

- `reference/screenshots/` cannot be recreated. Never delete or overwrite it.

## Project facts (every agent)

The files in `docs/agents/` are plain Markdown and are the single source of project facts for all agents.

- Read `product.md`, `tech.md` and `structure.md` there before starting work.
- `docs/agents/art.md` before changing `assets/**/*.png`, `docs/ART_REGENERATION.md`, `docs/art_regeneration.json`, `spritecook-assets.json`, `tools/art/**/*`
- `docs/agents/store.md` before changing `project.godot`, `export_presets.cfg`, `export.ps1` or `scripts/managers/AuthManager.cs`
- `docs/agents/godot.md` before changing `scripts/**/*.cs`, `scripts/**/*.gd`, `scenes/**/*`, `**/*.gdshader`
