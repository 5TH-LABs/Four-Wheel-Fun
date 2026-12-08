@AGENTS.md

## Claude Code specifics
- MCP: in Unity open **Tools > MCP Unity > Server Window**, then click the **Claude Code (Project)** button in that window; this writes `.mcp.json` (git-ignored, per machine). The targets are buttons inside the Server Window — the only menu item the package adds is the window itself. ("Claude Code" without "(Project)" writes your user-level `~/.claude.json` instead.)
- Attribution is disabled in `.claude/settings.json`. Never add Co-Authored-By or "Generated with Claude Code" lines.
