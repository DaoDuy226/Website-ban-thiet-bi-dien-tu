# Catalog seed data notes

`seed-data.json` is demo catalog input only. The listed reference prices were supplied for this task and were not re-researched or verified here. Stock quantities are simulated demo values, not actual inventory.

The Dell Inspiron 16 5640 price (`19,990,000` VND) is a provisional demo value because the task did not provide a reference price. It must not be presented as a verified market price.

`CatalogSeeder` reads `seed-data.json` and serializes each product's specifications JSON object into the current `Product.Specifications` string property. Specification values and configuration variants are illustrative demo data and have not been verified against manufacturer documentation. Confirm them before presenting them as official product specifications.

Variants use the fields currently represented by `ProductVariant`: display name, SKU, color, storage/configuration label, integer VND price, optional original price, simulated stock, and optional image URL. Some laptop RAM/SSD combinations are represented in the variant display name because the current entity has no separate RAM property. The seeder currently stores products and variants but does not seed `ProductImages`; product images remain empty and variant image URLs remain null. No image URLs were invented.

The seeder looks up the five categories and five brands by their existing `HasData` slugs and does not insert duplicate category or brand rows. The verified database currently contains 5 Categories, 5 Brands, 30 Products, 63 ProductVariants, and 0 ProductImages.
