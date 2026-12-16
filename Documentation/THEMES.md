# Theme guide

Owner > **Theme**. Each salon has its own theme, applied to the staff screens, invoices and the public booking page through CSS variables (`--brand`, `--side`, `--bg`, `--ink`, `--button`, `--accent`, `--radius`, `--font`).

Presets: Premium Black and Gold (default), Emerald Green, Royal Blue, Luxury Purple, Rose Pink, Minimal White, Dark Professional.
You can change the colours, corner roundness and font, choose light, dark or follow-the-device, and upload a **logo** and **favicon** (PNG, JPG, WEBP or ICO, 2 MB; large logos are shrunk to 600 px, other images to 1600 px).
Uploads count towards the plan's storage limit.

To add a preset, add a row to `ThemeService.Presets` in `src/SalonMitra.Web/Infrastructure/ThemeService.cs`. To style a new screen, use the CSS variables and existing classes in `wwwroot/css/site.css`; do not write inline scripts (the content security policy blocks them).
