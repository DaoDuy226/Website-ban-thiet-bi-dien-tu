# Catalog seed data notes

`seed-data.json` contains catalog seed data for the store's five categories, five brands, 30 products, and 63 variants. Stock quantities are simulated values for local development, and prices are reference VND values (Dell Inspiron 16 5640 uses `19,990,000` VND).

`CatalogSeeder` reads `seed-data.json`, validates all required fields and image URLs, and inserts:

- `Product` records with Vietnamese descriptions, technical specifications serialized to `Product.Specifications`, and `Product.ThumbnailUrl`.
- `ProductImage` gallery rows from each product's `images` array in order (`SortOrder = 0, 1, ...`). If `thumbnailUrl` is omitted, the seeder defaults it to the first gallery image URL.
- `ProductVariant` records with display name, SKU, color, storage/configuration label, integer VND price, optional original price, simulated stock, and `ImageUrl`.

## Specification sources

- Product specifications are compiled primarily from official manufacturer spec pages (`apple.com`, `samsung.com`, `mi.com`, `asus.com`, `dell.com`).
- For Apple devices where Apple does not publish battery capacity in `mAh`, battery specs use Apple's officially published ratings (video playback hours for iPhone, Wh and Wi-Fi usage hours for iPad, battery life hours for Apple Watch).
- Fields that manufacturers omit from consumer spec sheets (such as `RAM` for iPhone 16 / 16e / 16 Pro Max and iPad A16, retained to support the storefront's `CatalogFilter` RAM filter), together with reference VND prices and simulated stock quantities, should be treated as reference/development seed values rather than official manufacturer disclosures.

## Image sources

- Product images use model-specific verified HTTPS URLs from official manufacturer CDNs (`store.storeimages.cdn-apple.com`, `images.samsung.com`, `dlcdnwebimgs.asus.com`, `i02.appmifile.com`) and hotlink-safe retail/spec CDNs (`cdnv2.tgdd.vn`, `cdn2.cellphones.com.vn`, `fdn2.gsmarena.com`, `phucanhcdn.com`).
- Each of the 30 products has its own distinct `thumbnailUrl` (no shared thumbnails across different models), with distinct variant images assigned where available (such as color finishes and AirPods 4 vs. AirPods 4 ANC).
- External HTTPS URLs are preserved as-is by `Request.ToAbsoluteUrl(...)`. Existing products matched by slug are skipped without modifying them, so changes to `seed-data.json` only reach new databases.

The seeder looks up the five categories and five brands by their existing `HasData` slugs and does not insert duplicate category or brand rows.
