# Shared Web Packages Architecture

## Non-obvious boundaries and traps

- PrimeNG, `@primeuix/themes` and PrimeIcons are permanently banned. The commercial PrimeUI License conflicts with the workspace's `AGPL-3.0-only` requirement.
- Keep the unused `primeng` layer placeholder in [the layer order](../ui/styles/ui-kit-layer-order.css). Shared `ib-` rules must stay layered after Tailwind utilities and below unlayered component styles.
- Use peer dependencies only. Never import either app or merchant-only libraries. Update package exports and both apps' `tsconfig.json` paths together. Keep the theme entry separate to avoid loading the kit at startup.
- When changing [theme startup](../ui/bootstrap/ib-theme-startup.v1.js), bump its filename and update both apps' `angular.json` and `index.html` so cached browsers fetch it.
- Restrict palette overrides to screen media to preserve light-paper print colours. Change `ui/styles/fonts.css` and [font licensing](../ui/fonts/LICENSE) together when replacing fonts.

[Verify both apps](../README.md#verify-changes).
