# Feature architecture

The inherited plugin is already organized as partial `Plugin` feature files. Keep new work in focused files rather than adding unrelated logic to `Plugin.cs`.

Suggested boundaries for future Floofy work:

- `Rp/` — roleplay actions, consent checks, chat feedback and RP state.
- `Props/` — prop catalog, equip/unequip state, placement and visual assets.
- `Drinks/` — drink definitions, duration/intensity effects and cleanup.
- `UI/` — settings pages, reusable cards, icons and theme tokens.
- `Core/` — registration, persistence, lifecycle and shared services.

For every interaction that affects another player, preserve the inherited consent/permission checks and provide an immediate stop/cancel path. Keep UI drawing separate from state transitions so each feature can be tested independently. New catalog entries should be data-driven where possible rather than hard-coded into a large switch statement.
