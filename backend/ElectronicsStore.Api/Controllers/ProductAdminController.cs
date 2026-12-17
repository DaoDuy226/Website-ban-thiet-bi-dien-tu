using System.Globalization;
using System.Text;
using System.Text.Json;
using ElectronicsStore.Api.Common;
using ElectronicsStore.Api.Data;
using ElectronicsStore.Api.Dtos.Catalog;
using ElectronicsStore.Api.Entities;
using ElectronicsStore.Api.Services.Catalog;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ElectronicsStore.Api.Controllers;

/// <summary>Quản trị sản phẩm và biến thể (tạo/sửa/xóa, bật/tắt IsActive, giá, tồn kho). Chỉ Admin.</summary>
[ApiController]
[Route("api/admin/products")]
[Authorize(Roles = AppRoles.Admin)]
[Produces("application/json")]
public sealed class ProductAdminController(AppDbContext db) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<AdminProductListResponse>(StatusCodes.Status200OK)]
    public async Task<ActionResult<AdminProductListResponse>> GetAll(
        [FromQuery] AdminProductQuery query, CancellationToken ct)
    {
        var baseQuery = db.Products
            .AsNoTracking()
            .Include(p => p.Category)
            .Include(p => p.Brand)
            .Include(p => p.Variants.OrderBy(v => v.Id))
            .AsSplitQuery()
            .AsQueryable();

        if (query.CategoryId.HasValue)
        {
            baseQuery = baseQuery.Where(p => p.CategoryId == query.CategoryId.Value);
        }

        if (query.BrandId.HasValue)
        {
            baseQuery = baseQuery.Where(p => p.BrandId == query.BrandId.Value);
        }

        if (query.IsActive.HasValue)
        {
            baseQuery = baseQuery.Where(p => p.IsActive == query.IsActive.Value);
        }

        var allRows = await baseQuery
            .OrderByDescending(p => p.CreatedAt)
            .ThenByDescending(p => p.Id)
            .ToListAsync(ct);

        var normalizedSearch = TextNormalizer.Normalize(query.Q);
        if (normalizedSearch.Length > 0)
        {
            allRows = allRows.Where(p =>
            {
                var haystack = TextNormalizer.Normalize(string.Join(" ", [
                    p.Name,
                    p.Slug,
                    p.Category.Name,
                    p.Brand.Name,
                    .. p.Variants.Select(v => $"{v.Name} {v.Sku} {v.Color} {v.Storage}")
                ]));
                return haystack.Contains(normalizedSearch, StringComparison.Ordinal);
            }).ToList();
        }

        var totalCount = allRows.Count;
        var totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)query.PageSize));
        var page = Math.Min(query.Page, totalPages);
        var paged = allRows
            .Skip((page - 1) * query.PageSize)
            .Take(query.PageSize)
            .ToList();

        var ids = paged.Select(p => p.Id).ToList();
        var orderedProductIds = (await db.OrderItems
            .AsNoTracking()
            .Where(i => ids.Contains(i.ProductId))
            .Select(i => i.ProductId)
            .Distinct()
            .ToListAsync(ct)).ToHashSet();

        var items = paged.Select(p => ToDto(p, orderedProductIds.Contains(p.Id))).ToList();
        return Ok(new AdminProductListResponse(page, query.PageSize, totalCount, totalPages, items));
    }

    [HttpGet("{id:int}")]
    [ProducesResponseType<AdminProductDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AdminProductDto>> GetById(int id, CancellationToken ct)
    {
        var product = await db.Products
            .AsNoTracking()
            .Include(p => p.Category)
            .Include(p => p.Brand)
            .Include(p => p.Variants.OrderBy(v => v.Id))
            .AsSplitQuery()
            .FirstOrDefaultAsync(p => p.Id == id, ct);

        if (product is null)
        {
            return ProductNotFound();
        }

        var hasOrders = await db.OrderItems.AsNoTracking().AnyAsync(i => i.ProductId == id, ct);
        return Ok(ToDto(product, hasOrders));
    }

    [HttpPost]
    [ProducesResponseType<AdminProductDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Create(AdminProductUpsertRequest request, CancellationToken ct)
    {
        var validationError = await ValidateProductPayloadAsync(request, excludeProductId: null, ct);
        if (validationError is not null)
        {
            return validationError;
        }

        var slug = ResolveSlug(request.Slug, request.Name);
        var now = DateTime.UtcNow;
        var product = new Product
        {
            Name = request.Name.Trim(),
            Slug = slug,
            CategoryId = request.CategoryId,
            BrandId = request.BrandId,
            ShortDescription = TrimOrNull(request.ShortDescription),
            Description = TrimOrNull(request.Description),
            Specifications = TrimOrNull(request.Specifications),
            ThumbnailUrl = TrimOrNull(request.ThumbnailUrl),
            IsActive = request.IsActive,
            CreatedAt = now,
            UpdatedAt = now,
            Variants = request.Variants.Select(BuildVariant).ToList()
        };

        db.Products.Add(product);
        await db.SaveChangesAsync(ct);

        var created = await LoadAdminProductAsync(product.Id, ct);
        return CreatedAtAction(nameof(GetById), new { id = product.Id }, ToDto(created!, hasOrders: false));
    }

    [HttpPut("{id:int}")]
    [ProducesResponseType<AdminProductDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Update(int id, AdminProductUpsertRequest request, CancellationToken ct)
    {
        var product = await db.Products
            .Include(p => p.Variants)
            .FirstOrDefaultAsync(p => p.Id == id, ct);
        if (product is null)
        {
            return ProductNotFound();
        }

        var validationError = await ValidateProductPayloadAsync(request, excludeProductId: id, ct);
        if (validationError is not null)
        {
            return validationError;
        }

        product.Name = request.Name.Trim();
        product.Slug = ResolveSlug(request.Slug, request.Name);
        product.CategoryId = request.CategoryId;
        product.BrandId = request.BrandId;
        product.ShortDescription = TrimOrNull(request.ShortDescription);
        product.Description = TrimOrNull(request.Description);
        product.Specifications = TrimOrNull(request.Specifications);
        product.ThumbnailUrl = TrimOrNull(request.ThumbnailUrl);
        product.IsActive = request.IsActive;
        product.UpdatedAt = DateTime.UtcNow;

        var existingById = product.Variants.ToDictionary(v => v.Id);
        var keptIds = new HashSet<int>();

        foreach (var variantReq in request.Variants)
        {
            if (variantReq.Id is > 0 && existingById.TryGetValue(variantReq.Id.Value, out var existing))
            {
                keptIds.Add(existing.Id);
                ApplyVariantFields(existing, variantReq);
            }
            else
            {
                product.Variants.Add(BuildVariant(variantReq));
            }
        }

        var removedVariants = product.Variants
            .Where(v => v.Id > 0 && !keptIds.Contains(v.Id))
            .ToList();

        if (removedVariants.Count > 0)
        {
            var removedIds = removedVariants.Select(v => v.Id).ToList();
            var soldVariantIds = (await db.OrderItems
                .AsNoTracking()
                .Where(i => removedIds.Contains(i.VariantId))
                .Select(i => i.VariantId)
                .Distinct()
                .ToListAsync(ct)).ToHashSet();

            foreach (var variant in removedVariants)
            {
                if (soldVariantIds.Contains(variant.Id))
                {
                    // Biến thể đã phát sinh đơn hàng: ẩn mềm thay vì xóa cứng
                    variant.IsActive = false;
                }
                else
                {
                    db.ProductVariants.Remove(variant);
                }
            }
        }

        await db.SaveChangesAsync(ct);

        var updated = await LoadAdminProductAsync(id, ct);
        var hasOrders = await db.OrderItems.AsNoTracking().AnyAsync(i => i.ProductId == id, ct);
        return Ok(ToDto(updated!, hasOrders));
    }

    [HttpPatch("{id:int}/status")]
    [ProducesResponseType<AdminProductDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateStatus(int id, AdminProductStatusRequest request, CancellationToken ct)
    {
        var product = await db.Products.FirstOrDefaultAsync(p => p.Id == id, ct);
        if (product is null)
        {
            return ProductNotFound();
        }

        product.IsActive = request.IsActive;
        product.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);

        var updated = await LoadAdminProductAsync(id, ct);
        var hasOrders = await db.OrderItems.AsNoTracking().AnyAsync(i => i.ProductId == id, ct);
        return Ok(ToDto(updated!, hasOrders));
    }

    [HttpDelete("{id:int}")]
    [ProducesResponseType<AdminDeleteProductResult>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var product = await db.Products
            .Include(p => p.Variants)
            .FirstOrDefaultAsync(p => p.Id == id, ct);
        if (product is null)
        {
            return ProductNotFound();
        }

        var hasOrders = await db.OrderItems.AsNoTracking().AnyAsync(i => i.ProductId == id, ct);
        if (hasOrders)
        {
            product.IsActive = false;
            foreach (var variant in product.Variants)
            {
                variant.IsActive = false;
            }
            product.UpdatedAt = DateTime.UtcNow;
            await db.SaveChangesAsync(ct);

            return Ok(new AdminDeleteProductResult(
                id,
                Deleted: false,
                SoftHidden: true,
                Message: "Sản phẩm đã có trong đơn hàng nên đã được ẩn (IsActive = false) thay vì xóa cứng."));
        }

        db.Products.Remove(product);
        await db.SaveChangesAsync(ct);
        return Ok(new AdminDeleteProductResult(
            id,
            Deleted: true,
            SoftHidden: false,
            Message: "Đã xóa sản phẩm cùng toàn bộ biến thể và hình ảnh."));
    }

    [HttpPost("{productId:int}/variants")]
    [ProducesResponseType<AdminVariantDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> AddVariant(int productId, AdminVariantUpsertRequest request, CancellationToken ct)
    {
        var product = await db.Products.FirstOrDefaultAsync(p => p.Id == productId, ct);
        if (product is null)
        {
            return ProductNotFound();
        }

        var sku = request.Sku.Trim();
        if (await db.ProductVariants.AsNoTracking().AnyAsync(v => v.Sku == sku, ct))
        {
            return ApiProblem.Create(StatusCodes.Status409Conflict, "SKU_TAKEN",
                $"Mã SKU \"{sku}\" đã tồn tại.");
        }

        if (request.OriginalPrice.HasValue && request.OriginalPrice.Value < request.Price)
        {
            return ApiProblem.Create(StatusCodes.Status400BadRequest, "VALIDATION_ERROR",
                "Giá gốc phải lớn hơn hoặc bằng giá bán.");
        }

        var variant = BuildVariant(request);
        variant.ProductId = productId;
        product.UpdatedAt = DateTime.UtcNow;

        db.ProductVariants.Add(variant);
        await db.SaveChangesAsync(ct);

        return StatusCode(StatusCodes.Status201Created, ToVariantDto(variant));
    }

    [HttpPut("{productId:int}/variants/{variantId:int}")]
    [ProducesResponseType<AdminVariantDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> UpdateVariant(
        int productId, int variantId, AdminVariantUpsertRequest request, CancellationToken ct)
    {
        var variant = await db.ProductVariants
            .Include(v => v.Product)
            .FirstOrDefaultAsync(v => v.Id == variantId && v.ProductId == productId, ct);
        if (variant is null)
        {
            return VariantNotFound();
        }

        var sku = request.Sku.Trim();
        if (await db.ProductVariants.AsNoTracking().AnyAsync(v => v.Sku == sku && v.Id != variantId, ct))
        {
            return ApiProblem.Create(StatusCodes.Status409Conflict, "SKU_TAKEN",
                $"Mã SKU \"{sku}\" đã tồn tại.");
        }

        if (request.OriginalPrice.HasValue && request.OriginalPrice.Value < request.Price)
        {
            return ApiProblem.Create(StatusCodes.Status400BadRequest, "VALIDATION_ERROR",
                "Giá gốc phải lớn hơn hoặc bằng giá bán.");
        }

        ApplyVariantFields(variant, request);
        variant.Product.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);

        return Ok(ToVariantDto(variant));
    }

    [HttpDelete("{productId:int}/variants/{variantId:int}")]
    [ProducesResponseType<AdminDeleteProductResult>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteVariant(int productId, int variantId, CancellationToken ct)
    {
        var variant = await db.ProductVariants
            .Include(v => v.Product)
            .FirstOrDefaultAsync(v => v.Id == variantId && v.ProductId == productId, ct);
        if (variant is null)
        {
            return VariantNotFound();
        }

        var hasOrders = await db.OrderItems.AsNoTracking().AnyAsync(i => i.VariantId == variantId, ct);
        variant.Product.UpdatedAt = DateTime.UtcNow;

        if (hasOrders)
        {
            variant.IsActive = false;
            await db.SaveChangesAsync(ct);
            return Ok(new AdminDeleteProductResult(
                variantId,
                Deleted: false,
                SoftHidden: true,
                Message: "Biến thể đã có trong đơn hàng nên đã được ẩn (IsActive = false)."));
        }

        db.ProductVariants.Remove(variant);
        await db.SaveChangesAsync(ct);
        return Ok(new AdminDeleteProductResult(
            variantId,
            Deleted: true,
            SoftHidden: false,
            Message: "Đã xóa biến thể khỏi sản phẩm."));
    }

    private async Task<IActionResult?> ValidateProductPayloadAsync(
        AdminProductUpsertRequest request, int? excludeProductId, CancellationToken ct)
    {
        if (!await db.Categories.AsNoTracking().AnyAsync(c => c.Id == request.CategoryId, ct))
        {
            return ApiProblem.Create(StatusCodes.Status400BadRequest, "CATEGORY_NOT_FOUND",
                "Danh mục được chọn không tồn tại.");
        }

        if (!await db.Brands.AsNoTracking().AnyAsync(b => b.Id == request.BrandId, ct))
        {
            return ApiProblem.Create(StatusCodes.Status400BadRequest, "BRAND_NOT_FOUND",
                "Thương hiệu được chọn không tồn tại.");
        }

        if (!string.IsNullOrWhiteSpace(request.Specifications))
        {
            try
            {
                using var doc = JsonDocument.Parse(request.Specifications);
                if (doc.RootElement.ValueKind != JsonValueKind.Object)
                {
                    return ApiProblem.Create(StatusCodes.Status400BadRequest, "INVALID_SPECIFICATIONS",
                        "Thông số kỹ thuật phải là JSON object hợp lệ.");
                }
            }
            catch (JsonException)
            {
                return ApiProblem.Create(StatusCodes.Status400BadRequest, "INVALID_SPECIFICATIONS",
                    "Chuỗi JSON thông số kỹ thuật không đúng định dạng.");
            }
        }

        var slug = ResolveSlug(request.Slug, request.Name);
        if (string.IsNullOrEmpty(slug))
        {
            return ApiProblem.Create(StatusCodes.Status400BadRequest, "VALIDATION_ERROR",
                "Không thể tạo slug hợp lệ từ tên sản phẩm.");
        }

        var slugExists = await db.Products.AsNoTracking()
            .AnyAsync(p => p.Slug == slug && (!excludeProductId.HasValue || p.Id != excludeProductId.Value), ct);
        if (slugExists)
        {
            return ApiProblem.Create(StatusCodes.Status409Conflict, "SLUG_TAKEN",
                $"Slug \"{slug}\" đã được sử dụng cho sản phẩm khác.");
        }

        var seenSkus = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var variant in request.Variants)
        {
            var sku = variant.Sku.Trim();
            if (!seenSkus.Add(sku))
            {
                return ApiProblem.Create(StatusCodes.Status400BadRequest, "DUPLICATE_SKU",
                    $"Mã SKU \"{sku}\" bị trùng trong danh sách biến thể.");
            }
            if (variant.OriginalPrice.HasValue && variant.OriginalPrice.Value < variant.Price)
            {
                return ApiProblem.Create(StatusCodes.Status400BadRequest, "VALIDATION_ERROR",
                    $"Giá gốc của biến thể \"{variant.Name}\" phải lớn hơn hoặc bằng giá bán.");
            }
        }

        var skuList = seenSkus.ToList();
        var conflictingSku = await db.ProductVariants.AsNoTracking()
            .Where(v => skuList.Contains(v.Sku) && (!excludeProductId.HasValue || v.ProductId != excludeProductId.Value))
            .Select(v => v.Sku)
            .FirstOrDefaultAsync(ct);

        if (conflictingSku is not null)
        {
            return ApiProblem.Create(StatusCodes.Status409Conflict, "SKU_TAKEN",
                $"Mã SKU \"{conflictingSku}\" đã tồn tại ở sản phẩm khác.");
        }

        return null;
    }

    private Task<Product?> LoadAdminProductAsync(int id, CancellationToken ct) =>
        db.Products
            .AsNoTracking()
            .Include(p => p.Category)
            .Include(p => p.Brand)
            .Include(p => p.Variants.OrderBy(v => v.Id))
            .AsSplitQuery()
            .FirstOrDefaultAsync(p => p.Id == id, ct);

    private AdminProductDto ToDto(Product product, bool hasOrders)
    {
        var variants = product.Variants.OrderBy(v => v.Id).Select(ToVariantDto).ToList();
        var activeVariants = variants.Where(v => v.IsActive).ToList();
        var pricePool = activeVariants.Count > 0 ? activeVariants : variants;

        return new AdminProductDto(
            product.Id,
            product.Name,
            product.Slug,
            product.CategoryId,
            product.Category.Name,
            product.BrandId,
            product.Brand.Name,
            product.ShortDescription,
            product.Description,
            SpecParser.Parse(product.Specifications),
            Request.ToAbsoluteUrl(product.ThumbnailUrl),
            product.IsActive,
            hasOrders,
            variants.Sum(v => v.StockQuantity),
            pricePool.Count > 0 ? pricePool.Min(v => v.Price) : 0,
            pricePool.Count > 0 ? pricePool.Max(v => v.Price) : 0,
            DateTime.SpecifyKind(product.CreatedAt, DateTimeKind.Utc),
            product.UpdatedAt.HasValue ? DateTime.SpecifyKind(product.UpdatedAt.Value, DateTimeKind.Utc) : null,
            variants);
    }

    private AdminVariantDto ToVariantDto(ProductVariant v) =>
        new(v.Id, v.Name, v.Sku, v.Color, v.Storage, v.Price, v.OriginalPrice,
            v.StockQuantity, Request.ToAbsoluteUrl(v.ImageUrl), v.IsActive);

    private static ProductVariant BuildVariant(AdminVariantUpsertRequest req) => new()
    {
        Name = req.Name.Trim(),
        Sku = req.Sku.Trim(),
        Color = TrimOrNull(req.Color),
        Storage = TrimOrNull(req.Storage),
        Price = req.Price,
        OriginalPrice = req.OriginalPrice,
        StockQuantity = req.StockQuantity,
        ImageUrl = TrimOrNull(req.ImageUrl),
        IsActive = req.IsActive
    };

    private static void ApplyVariantFields(ProductVariant target, AdminVariantUpsertRequest req)
    {
        target.Name = req.Name.Trim();
        target.Sku = req.Sku.Trim();
        target.Color = TrimOrNull(req.Color);
        target.Storage = TrimOrNull(req.Storage);
        target.Price = req.Price;
        target.OriginalPrice = req.OriginalPrice;
        target.StockQuantity = req.StockQuantity;
        target.ImageUrl = TrimOrNull(req.ImageUrl);
        target.IsActive = req.IsActive;
    }

    private static string? TrimOrNull(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static string ResolveSlug(string? rawSlug, string fallbackName)
    {
        var source = string.IsNullOrWhiteSpace(rawSlug) ? fallbackName : rawSlug;
        var decomposed = source.Trim().ToLowerInvariant().Replace('đ', 'd').Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(decomposed.Length);
        var lastWasDash = false;

        foreach (var ch in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) == UnicodeCategory.NonSpacingMark)
            {
                continue;
            }
            if (char.IsAsciiLetterOrDigit(ch))
            {
                sb.Append(ch);
                lastWasDash = false;
            }
            else if (!lastWasDash && sb.Length > 0)
            {
                sb.Append('-');
                lastWasDash = true;
            }
        }

        return sb.ToString().Trim('-');
    }

    private static ObjectResult ProductNotFound() =>
        ApiProblem.Create(StatusCodes.Status404NotFound, "PRODUCT_NOT_FOUND", "Không tìm thấy sản phẩm.");

    private static ObjectResult VariantNotFound() =>
        ApiProblem.Create(StatusCodes.Status404NotFound, "VARIANT_NOT_FOUND", "Không tìm thấy biến thể sản phẩm.");
}
