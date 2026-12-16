# Premium UI and customer shop

## Premium UI (all staff screens)
- `wwwroot/css/premium.css` (loaded after `site.css`) and `wwwroot/js/motion.js`. The existing theme system is kept; defaults are now lavender, deep purple, warm white and charcoal with Plus Jakarta Sans. Salons that saved their own theme keep it.
- Collapsible sidebar (desktop), profile menu, salon chip, KPI cards with icons, sticky-header tables with search and paging for long tables, toasts, dialogs, skeletons, empty states, print layouts.
- Motion is 120 to 240 ms and is switched off under `prefers-reduced-motion`.
- Reports: filter presets, KPI cards, line / area / bar / doughnut charts drawn only from the report's own rows, and growth % against the previous equal period only when that period has data. Calculations, exports and filters are unchanged.

## Customer shop (`/shop/{salon-slug}`, MVC area `Shop`)
Own layout and home page. Sign-in reuses the booking portal's customer accounts. Customers only ever reach their own orders and profile.
- Home, hairstyles, services (booking links), products with search / category / price / stock / sort, product page with gallery, cart, checkout, order confirmation, order history and cancel, profile with photo.
- Branch choice: single branch is automatic; otherwise nearest first with browser location (not stored), or by city / area / name. The choice is remembered and the cart is re-checked against the new branch.
- Prices, GST and stock are always taken from the server at checkout (same calculation as the till). A product is shown only if it is active, switched on online and assigned to that branch.
- **Payment is pay-at-branch only.** Online card/UPI for shop orders is not connected and the checkout says so; nothing pretends to be paid.
- Stock is checked when the order is placed and taken when staff bill it (Shop orders, "Bill and hand over"), not reserved.

## Owner tools
- **Online store** (Owner menu): open or close the shop, per-product online switch, branches, featured flag and description; featured services; hairstyles; branch location and city / area; home banners.
- **Shop orders** (Billing permission): confirm, ready, bill and hand over (creates a normal invoice and payment), cancel with a reason.
- Pictures: drag and drop, several files, position and zoom per crop, replace / delete. The original is kept; display versions (WebP or JPEG, widths 160 to 1600, never enlarged) are cut on demand and cached. Ratios: product 1:1 shown whole, hairstyle 4:5, service 4:3, branch 16:9, banner 21:9, profile 1:1. Missing pictures fall back to our own illustrations in `wwwroot/img/shop`.

## Database (additive only, migration `ShopStorefront`)
New tables `ItemImages`, `HairStyles`, `ProductBranches`, `ShopOrders`, `ShopOrderLines`. New columns: `Branches` Latitude, Longitude, City, Area; `Tenants` ShopEnabled; `Products` ShowOnline, IsFeatured, Description; `Services` IsFeatured. Nothing is dropped or changed; existing rows keep their values (shop off by default).

## Limits
Illustrations, not photographs, are the default imagery. No topbar branch switcher (screens keep their own branch filters). New shop and storefront text is English only (language switch covers the older screens). Cropping is by focal point and zoom, not a free-hand tool.
