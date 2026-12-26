# Catalog seed data notes

`seed-data.json` contains catalog seed data for the store's five categories, five brands, 30 products, and 63 variants. Stock quantities are simulated values for local development, and prices are reference VND values (Dell Inspiron 16 5640 uses `19,990,000` VND).

`CatalogSeeder` reads `seed-data.json`, validates all required fields and image URLs, and inserts:

- `Product` records with Vietnamese descriptions, real technical specifications serialized to `Product.Specifications`, and `Product.ThumbnailUrl`.
- `ProductImage` gallery rows from each product's `images` array in order (`SortOrder = 0, 1, ...`). If `thumbnailUrl` is omitted, the seeder defaults it to the first gallery image URL.
- `ProductVariant` records with display name, SKU, color, storage/configuration label, integer VND price, optional original price, simulated stock, and `ImageUrl`.

Image URLs use verified HTTPS stock photos (Unsplash) and are preserved as-is by `Request.ToAbsoluteUrl(...)`. Existing products matched by slug are skipped without modifying them.

The seeder looks up the five categories and five brands by their existing `HasData` slugs and does not insert duplicate category or brand rows.
