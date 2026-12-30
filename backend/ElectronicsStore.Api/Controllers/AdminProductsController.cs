using ElectronicsStore.Api.Common;
using ElectronicsStore.Api.Data;
using ElectronicsStore.Api.Dtos.Catalog;
using ElectronicsStore.Api.Entities;
using ElectronicsStore.Api.Services;
using ElectronicsStore.Api.Services.Catalog;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ElectronicsStore.Api.Controllers;

/// <summary>
/// Admin thêm, sửa, ẩn/hiện, xóa sản phẩm và biến thể. Chỉ Admin.
/// Ảnh gallery dùng các API ở AdminImagesController (/api/admin/products/{id}/images).
/// </summary>
[ApiController]
[Route("api/admin/products")]
[Authorize(Roles = AppRoles.Admin)]
[Produces("application/json")]
public sealed class AdminProductsController(AppDbContext db, ImageReferences imageRefs) : ControllerBase
{
    // ===================== SẢN PHẨM =====================

    /// <summary>Danh sách sản phẩm (kể cả đang ẩn), lọc + tìm + phân trang. Mới nhất lên đầu.</summary>
    [HttpGet]
    [ProducesResponseType<AdminProductListResponse>(StatusCodes.Status200OK)]
    public async Task<ActionResult<AdminProductListResponse>> GetList([FromQuery] AdminProductQuery query, CancellationToken ct)
    {
        if (!AdminPaginationOffset.TryGetSkipOffset(query.Page, query.PageSize, out var offset))
            return InvalidField("page", "Pagination offset exceeds the supported range.");

        var products = db.Products.AsNoTracking();

        if (query.CategoryId is int categoryId)
        {
            products = products.Where(p => p.CategoryId == categoryId);
        }
        if (query.BrandId is int brandId)
        {
            products = products.Where(p => p.BrandId == brandId);
        }
        if (query.IsActive is bool isActive)
        {
            products = products.Where(p => p.IsActive == isActive);
        }
        if (!string.IsNullOrWhiteSpace(query.Q))
        {
            var keyword = query.Q.Trim();
            var slugKeyword = SlugHelper.ToSlug(keyword); // "điện thoại" → "dien-thoai", tìm được cả khi gõ có dấu
            products = products.Where(p =>
                p.Name.Contains(keyword)
                || (slugKeyword != "" && p.Slug.Contains(slugKeyword))
                || p.Variants.Any(v => v.Sku.Contains(keyword)));
        }

        var totalCount = await products.CountAsync(ct);

        var rows = await products
            .OrderByDescending(p => p.CreatedAt)
            .ThenByDescending(p => p.Id)
            .Skip(offset)
            .Take(query.PageSize)
            .Select(p => new
            {
                p.Id, p.Name, p.Slug, p.CategoryId, CategoryName = p.Category.Name,
                p.BrandId, BrandName = p.Brand.Name, p.ThumbnailUrl, p.IsActive, p.CreatedAt,
                VariantCount = p.Variants.Count(),
                TotalStock = p.Variants.Sum(v => (int?)v.StockQuantity) ?? 0,
                MinPrice = p.Variants.Min(v => (long?)v.Price) ?? 0,
                MaxPrice = p.Variants.Max(v => (long?)v.Price) ?? 0
            })
            .ToListAsync(ct);

        var items = rows.Select(p => new AdminProductListItemDto(
                p.Id, p.Name, p.Slug, p.CategoryId, p.CategoryName, p.BrandId, p.BrandName,
                Request.ToAbsoluteUrl(p.ThumbnailUrl), p.IsActive, p.VariantCount, p.TotalStock,
                p.MinPrice, p.MaxPrice, AsUtc(p.CreatedAt)))
            .ToList();

        return Ok(new AdminProductListResponse(query.Page, query.PageSize, totalCount, items));
    }

    /// <summary>Chi tiết sản phẩm để mở form sửa: thông số, biến thể, ảnh.</summary>
    [HttpGet("{id:int}")]
    [ProducesResponseType<AdminProductDetailDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AdminProductDetailDto>> GetById(int id, CancellationToken ct)
    {
        var detail = await LoadDetailAsync(id, ct);
        return detail is null ? ProductNotFound() : Ok(detail);
    }

    /// <summary>Thêm sản phẩm kèm ít nhất một biến thể. Slug bỏ trống thì tự tạo từ tên.</summary>
    [HttpPost]
    [ProducesResponseType<AdminProductDetailDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AdminProductDetailDto>> Create(AdminCreateProductRequest request, CancellationToken ct)
    {
        using var imageLock = await imageRefs.LockAsync(ct);
        var product = new Product { CreatedAt = DateTime.UtcNow };
        var error = await ApplyProductAsync(product, request, ct);
        if (error is not null)
        {
            return error;
        }

        // Kiểm tra SKU: không trùng nhau trong form, không trùng với biến thể đã có
        var skus = request.Variants.Select(v => v.Sku.Trim()).ToList();
        var duplicate = skus.GroupBy(s => s, StringComparer.OrdinalIgnoreCase).FirstOrDefault(g => g.Count() > 1);
        if (duplicate is not null)
        {
            return InvalidField("variants", $"Mã SKU \"{duplicate.Key}\" bị lặp trong danh sách biến thể.");
        }
        var takenSku = await db.ProductVariants.Where(v => skus.Contains(v.Sku)).Select(v => v.Sku).FirstOrDefaultAsync(ct);
        if (takenSku is not null)
        {
            return SkuTaken(takenSku);
        }

        foreach (var variantRequest in request.Variants)
        {
            var variant = new ProductVariant();
            var variantError = await ApplyVariantAsync(variant, variantRequest, ct);
            if (variantError is not null)
            {
                return variantError;
            }
            product.Variants.Add(variant);
        }

        db.Products.Add(product);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (MapSaveError(ex) is { } saveError)
        {
            return saveError;
        }

        return CreatedAtAction(nameof(GetById), new { id = product.Id }, await LoadDetailAsync(product.Id, ct));
    }

    /// <summary>Sửa thông tin chung của sản phẩm. Biến thể sửa riêng bằng các API /variants bên dưới.</summary>
    [HttpPut("{id:int}")]
    [ProducesResponseType<AdminProductDetailDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AdminProductDetailDto>> Update(int id, AdminProductRequest request, CancellationToken ct)
    {
        using var imageLock = await imageRefs.LockAsync(ct);
        var product = await db.Products.FirstOrDefaultAsync(p => p.Id == id, ct);
        if (product is null)
        {
            return ProductNotFound();
        }

        var oldThumbnail = product.ThumbnailUrl;
        var error = await ApplyProductAsync(product, request, ct);
        if (error is not null)
        {
            return error;
        }

        product.UpdatedAt = DateTime.UtcNow;
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            return ProductNotFound();   // vừa bị admin khác xóa
        }
        catch (DbUpdateException ex) when (MapSaveError(ex) is { } saveError)
        {
            return saveError;
        }
        if (oldThumbnail != product.ThumbnailUrl)
        {
            await imageRefs.CleanupAsync([oldThumbnail], ImageReferences.ProductFolders);
        }
        return await LoadDetailAsync(id, ct) is { } detail ? Ok(detail) : ProductNotFound();
    }

    /// <summary>Ẩn (isActive = false) hoặc hiện lại sản phẩm trên trang khách.</summary>
    [HttpPatch("{id:int}/status")]
    [ProducesResponseType<AdminProductDetailDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AdminProductDetailDto>> UpdateStatus(int id, AdminProductStatusRequest request, CancellationToken ct)
    {
        var updated = await db.Products
            .Where(p => p.Id == id)
            .ExecuteUpdateAsync(s => s
                .SetProperty(p => p.IsActive, request.IsActive)
                .SetProperty(p => p.UpdatedAt, DateTime.UtcNow), ct);

        return updated > 0 && await LoadDetailAsync(id, ct) is { } detail ? Ok(detail) : ProductNotFound();
    }

    /// <summary>
    /// Xóa hẳn sản phẩm (kèm biến thể, ảnh, đánh giá). Sản phẩm đã có trong đơn hàng thì không xóa được (409),
    /// vì lịch sử đơn cần giữ lại; khi đó hãy ẩn sản phẩm bằng PATCH /status.
    /// </summary>
    [HttpDelete("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        using var imageLock = await imageRefs.LockAsync(ct);
        var product = await db.Products
            .Include(p => p.Images)
            .Include(p => p.Variants)
            .FirstOrDefaultAsync(p => p.Id == id, ct);
        if (product is null)
        {
            return ProductNotFound();
        }

        if (await db.OrderItems.AnyAsync(i => i.ProductId == id, ct))
        {
            return ProductHasOrders();
        }

        var files = product.Images.Select(i => i.Url)
            .Append(product.ThumbnailUrl)
            .Concat(product.Variants.Select(v => v.ImageUrl))
            .ToList();

        db.Products.Remove(product);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            return await db.Products.AsNoTracking().AnyAsync(p => p.Id == id, ct)
                ? ApiProblem.Create(StatusCodes.Status409Conflict, "PRODUCT_CHANGED",
                    "Sản phẩm vừa được người khác cập nhật. Hãy tải lại rồi thử lại.")
                : ProductNotFound();
        }
        catch (DbUpdateException ex) when (DbErrors.Violates(ex,
            DbErrors.OrderItemProduct, DbErrors.OrderItemVariant, DbErrors.OrderItemFlashSaleItem))
        {
            return ProductHasOrders();   // khách vừa đặt hàng sau bước kiểm tra
        }

        // Xóa file ảnh sau khi DB đã lưu xong (bỏ qua link ngoài và ảnh còn bản ghi khác dùng)
        await imageRefs.CleanupAsync(files, ImageReferences.ProductFolders);

        return NoContent();
    }

    // ===================== BIẾN THỂ =====================

    /// <summary>Thêm một biến thể (màu/dung lượng) cho sản phẩm.</summary>
    [HttpPost("{productId:int}/variants")]
    [ProducesResponseType<AdminVariantDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AdminVariantDto>> AddVariant(int productId, AdminVariantRequest request, CancellationToken ct)
    {
        using var imageLock = await imageRefs.LockAsync(ct);
        if (!await db.Products.AnyAsync(p => p.Id == productId, ct))
        {
            return ProductNotFound();
        }

        var sku = request.Sku.Trim();
        if (await db.ProductVariants.AnyAsync(v => v.Sku == sku, ct))
        {
            return SkuTaken(sku);
        }

        var variant = new ProductVariant { ProductId = productId };
        var error = await ApplyVariantAsync(variant, request, ct);
        if (error is not null)
        {
            return error;
        }

        db.ProductVariants.Add(variant);
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (MapSaveError(ex) is { } saveError)
        {
            return saveError;
        }
        await TouchProductAsync(productId, ct);
        await transaction.CommitAsync(ct);

        return StatusCode(StatusCodes.Status201Created, ToVariantDto(variant, hasOrders: false));
    }

    /// <summary>Sửa biến thể: giá, tồn kho, màu, ảnh, ẩn/hiện.</summary>
    [HttpPut("{productId:int}/variants/{variantId:int}")]
    [ProducesResponseType<AdminVariantDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AdminVariantDto>> UpdateVariant(
        int productId, int variantId, AdminVariantRequest request, CancellationToken ct)
    {
        using var imageLock = await imageRefs.LockAsync(ct);
        var variant = await db.ProductVariants.FirstOrDefaultAsync(v => v.Id == variantId && v.ProductId == productId, ct);
        if (variant is null)
        {
            return VariantNotFound();
        }

        var sku = request.Sku.Trim();
        if (await db.ProductVariants.AnyAsync(v => v.Sku == sku && v.Id != variantId, ct))
        {
            return SkuTaken(sku);
        }

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        if (request.Price != variant.Price)
        {
            var priceError = await CheckFlashSalePriceAsync(variantId, request.Price, ct);
            if (priceError is not null)
            {
                return priceError;
            }
        }

        var oldImage = variant.ImageUrl;
        var error = await ApplyVariantAsync(variant, request, ct);
        if (error is not null)
        {
            return error;
        }

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            return VariantNotFound();   // vừa bị admin khác xóa
        }
        catch (DbUpdateException ex) when (MapSaveError(ex) is { } saveError)
        {
            return saveError;
        }
        await TouchProductAsync(productId, ct);
        await transaction.CommitAsync(ct);
        if (oldImage != variant.ImageUrl)
        {
            await imageRefs.CleanupAsync([oldImage], ImageReferences.ProductFolders);
        }

        var hasOrders = await db.OrderItems.AnyAsync(i => i.VariantId == variantId, ct);
        return Ok(ToVariantDto(variant, hasOrders));
    }

    /// <summary>
    /// Xóa biến thể. Không xóa được biến thể đã có trong đơn hàng (hãy ẩn bằng isActive = false)
    /// và không xóa biến thể cuối cùng của sản phẩm.
    /// </summary>
    [HttpDelete("{productId:int}/variants/{variantId:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> DeleteVariant(int productId, int variantId, CancellationToken ct)
    {
        using var imageLock = await imageRefs.LockAsync(ct);
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        // Sản phẩm còn 2 biến thể, hai admin mỗi người xóa một cái: phải đếm và xóa lần lượt để luôn còn ít nhất 1
        if (!await SqlAppLock.TryAcquireAsync(db, SqlAppLock.ProductVariants(productId), ct))
        {
            return Busy();
        }

        var variant = await db.ProductVariants.FirstOrDefaultAsync(v => v.Id == variantId && v.ProductId == productId, ct);
        if (variant is null)
        {
            return VariantNotFound();
        }

        if (await db.OrderItems.AnyAsync(i => i.VariantId == variantId, ct))
        {
            return VariantHasOrders();
        }
        if (await db.ProductVariants.CountAsync(v => v.ProductId == productId, ct) <= 1)
        {
            return ApiProblem.Create(StatusCodes.Status409Conflict, "LAST_VARIANT",
                "Sản phẩm cần ít nhất một biến thể. Hãy thêm biến thể khác trước khi xóa biến thể này.");
        }

        var imageUrl = variant.ImageUrl;
        db.ProductVariants.Remove(variant);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            return VariantNotFound();
        }
        catch (DbUpdateException ex) when (DbErrors.Violates(ex, DbErrors.OrderItemVariant, DbErrors.OrderItemFlashSaleItem))
        {
            return VariantHasOrders();   // khách vừa đặt hàng sau bước kiểm tra
        }
        await TouchProductAsync(productId, ct);
        await transaction.CommitAsync(ct);
        await imageRefs.CleanupAsync([imageUrl], ImageReferences.ProductFolders);

        return NoContent();
    }

    // ===================== HÀM PHỤ =====================

    /// <summary>
    /// Các bước kiểm tra trước khi lưu có thể bị request khác chen vào giữa; ràng buộc của DB chặn lại và lỗi được đổi
    /// sang đúng mã ở đây. Trả null nếu là lỗi khác (để lỗi đi tiếp thành 500).
    /// </summary>
    private static ObjectResult? MapSaveError(DbUpdateException ex)
    {
        if (DbErrors.Violates(ex, DbErrors.ProductSlug))
        {
            return SlugTaken("Slug vừa được dùng cho sản phẩm khác.");
        }
        if (DbErrors.Violates(ex, DbErrors.VariantSku))
        {
            return ApiProblem.Create(StatusCodes.Status409Conflict, "SKU_TAKEN", "Mã SKU vừa được dùng cho biến thể khác.");
        }
        if (DbErrors.Violates(ex, DbErrors.ProductCategory))
        {
            return InvalidField("categoryId", "Danh mục không tồn tại.");
        }
        if (DbErrors.Violates(ex, DbErrors.ProductBrand))
        {
            return InvalidField("brandId", "Thương hiệu không tồn tại.");
        }
        return DbErrors.Violates(ex, DbErrors.VariantProduct) ? ProductNotFound() : null;
    }

    /// <summary>
    /// Giá bán mới phải cao hơn giá sale của các đợt đang bật chưa kết thúc,
    /// nếu không đợt sale sẽ âm thầm mất tác dụng. Gọi trong transaction.
    /// </summary>
    private async Task<ObjectResult?> CheckFlashSalePriceAsync(int variantId, long newPrice, CancellationToken ct)
    {
        if (!await SqlAppLock.TryAcquireAsync(db, SqlAppLock.FlashSales, ct))
        {
            return Busy();
        }

        var now = DateTime.UtcNow;
        var sale = await db.FlashSaleItems
            .AsNoTracking()
            .Where(i => i.ProductVariantId == variantId
                        && i.SalePrice >= newPrice
                        && i.FlashSale.IsActive
                        && i.FlashSale.EndsAt > now)
            .Select(i => new { i.FlashSale.Name, i.SalePrice })
            .FirstOrDefaultAsync(ct);
        return sale is null
            ? null
            : ApiProblem.Create(StatusCodes.Status409Conflict, "PRICE_BELOW_FLASH_SALE",
                $"Giá bán phải cao hơn giá sale {sale.SalePrice:N0} đ trong đợt \"{sale.Name}\". Hãy sửa giá sale hoặc tắt đợt trước.");
    }

    /// <summary>Kiểm tra rồi gán thông tin chung vào sản phẩm. Trả về lỗi nếu không hợp lệ.</summary>
    private async Task<ObjectResult?> ApplyProductAsync(Product product, AdminProductRequest request, CancellationToken ct)
    {
        var name = request.Name.Trim();
        if (name.Length == 0)
        {
            return InvalidField("name", "Vui lòng nhập tên sản phẩm.");
        }

        var slug = SlugHelper.ToSlug(string.IsNullOrWhiteSpace(request.Slug) ? name : request.Slug);
        if (slug.Length == 0)
        {
            return InvalidField("slug", "Slug chỉ gồm chữ không dấu, số và dấu gạch ngang.");
        }
        if (await db.Products.AnyAsync(p => p.Slug == slug && p.Id != product.Id, ct))
        {
            return SlugTaken($"Slug \"{slug}\" đã được dùng cho sản phẩm khác.");
        }
        if (!await db.Categories.AnyAsync(c => c.Id == request.CategoryId, ct))
        {
            return InvalidField("categoryId", "Danh mục không tồn tại.");
        }
        if (!await db.Brands.AnyAsync(b => b.Id == request.BrandId, ct))
        {
            return InvalidField("brandId", "Thương hiệu không tồn tại.");
        }

        var thumbnail = await imageRefs.ResolveAsync(
            request.ThumbnailUrl, product.ThumbnailUrl, Request.Host, Request.PathBase, ct);
        if (thumbnail.Error is not null)
        {
            return InvalidField("thumbnailUrl", thumbnail.Error);
        }

        product.Name = name;
        product.Slug = slug;
        product.CategoryId = request.CategoryId;
        product.BrandId = request.BrandId;
        product.ShortDescription = TrimOrNull(request.ShortDescription);
        product.Description = TrimOrNull(request.Description);
        product.Specifications = DimensionParser.Write(
            request.Specifications,
            request.DimensionsSent ? request.Dimensions?.ToDto() : DimensionParser.Parse(product.Specifications));
        product.ThumbnailUrl = thumbnail.Url;
        product.IsActive = request.IsActive;
        return null;
    }

    private async Task<ObjectResult?> ApplyVariantAsync(
        ProductVariant variant, AdminVariantRequest request, CancellationToken ct)
    {
        var name = request.Name.Trim();
        var sku = request.Sku.Trim();
        if (name.Length == 0)
        {
            return InvalidField("name", "Vui lòng nhập tên biến thể.");
        }
        if (sku.Length == 0)
        {
            return InvalidField("sku", "Vui lòng nhập mã SKU.");
        }
        if (request.OriginalPrice is long original && original < request.Price)
        {
            return InvalidField("originalPrice", $"Giá gốc của \"{name}\" phải lớn hơn hoặc bằng giá bán.");
        }

        var image = await imageRefs.ResolveAsync(
            request.ImageUrl, variant.ImageUrl, Request.Host, Request.PathBase, ct);
        if (image.Error is not null)
        {
            return InvalidField("imageUrl", image.Error);
        }

        variant.Name = name;
        variant.Sku = sku;
        variant.Color = TrimOrNull(request.Color);
        variant.Storage = TrimOrNull(request.Storage);
        variant.Price = request.Price;
        variant.OriginalPrice = request.OriginalPrice;
        variant.StockQuantity = request.StockQuantity;
        variant.ImageUrl = image.Url;
        variant.IsActive = request.IsActive;
        return null;
    }

    private Task TouchProductAsync(int productId, CancellationToken ct) =>
        db.Products.Where(p => p.Id == productId)
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.UpdatedAt, DateTime.UtcNow), ct);

    private async Task<AdminProductDetailDto?> LoadDetailAsync(int id, CancellationToken ct)
    {
        var p = await db.Products
            .AsNoTracking()
            .Include(x => x.Category)
            .Include(x => x.Brand)
            .Include(x => x.Variants)
            .Include(x => x.Images)
            .AsSplitQuery()
            .FirstOrDefaultAsync(x => x.Id == id, ct);
        if (p is null)
        {
            return null;
        }

        var soldVariantIds = (await db.OrderItems
                .Where(i => i.ProductId == id)
                .Select(i => i.VariantId)
                .Distinct()
                .ToListAsync(ct))
            .ToHashSet();

        return new AdminProductDetailDto(
            p.Id, p.Name, p.Slug,
            p.CategoryId, p.Category.Name,
            p.BrandId, p.Brand.Name,
            p.ShortDescription, p.Description,
            DimensionParser.WithoutDimensions(SpecParser.Parse(p.Specifications)),
            Request.ToAbsoluteUrl(p.ThumbnailUrl),
            p.IsActive,
            soldVariantIds.Count > 0,
            AsUtc(p.CreatedAt),
            p.UpdatedAt is null ? null : AsUtc(p.UpdatedAt.Value),
            p.Variants.OrderBy(v => v.Id).Select(v => ToVariantDto(v, soldVariantIds.Contains(v.Id))).ToList(),
            p.Images.OrderBy(i => i.SortOrder).ThenBy(i => i.Id)
                .Select(i => new ProductImageDto(i.Id, Request.ToAbsoluteUrl(i.Url)!, i.SortOrder)).ToList(),
            DimensionParser.Parse(p.Specifications, p.Category.Slug));
    }

    private AdminVariantDto ToVariantDto(ProductVariant v, bool hasOrders) => new(
        v.Id, v.Name, v.Sku, v.Color, v.Storage, v.Price, v.OriginalPrice,
        v.StockQuantity, Request.ToAbsoluteUrl(v.ImageUrl), v.IsActive, hasOrders);

    private static string? TrimOrNull(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static DateTime AsUtc(DateTime value) => DateTime.SpecifyKind(value, DateTimeKind.Utc);

    private static ObjectResult SlugTaken(string message) =>
        ApiProblem.Create(StatusCodes.Status409Conflict, "SLUG_TAKEN", message);

    private static ObjectResult ProductHasOrders() =>
        ApiProblem.Create(StatusCodes.Status409Conflict, "PRODUCT_HAS_ORDERS",
            "Sản phẩm đã có trong đơn hàng nên không thể xóa. Hãy ẩn sản phẩm thay vì xóa.");

    private static ObjectResult VariantHasOrders() =>
        ApiProblem.Create(StatusCodes.Status409Conflict, "VARIANT_HAS_ORDERS",
            "Biến thể đã có trong đơn hàng nên không thể xóa. Hãy ẩn biến thể (isActive = false).");

    private static ObjectResult Busy() =>
        ApiProblem.Create(StatusCodes.Status503ServiceUnavailable, "PRODUCT_BUSY",
            "Sản phẩm đang được người khác cập nhật. Vui lòng thử lại.");

    private static ObjectResult ProductNotFound() =>
        ApiProblem.Create(StatusCodes.Status404NotFound, "PRODUCT_NOT_FOUND", "Không tìm thấy sản phẩm.");

    private static ObjectResult VariantNotFound() =>
        ApiProblem.Create(StatusCodes.Status404NotFound, "VARIANT_NOT_FOUND", "Không tìm thấy biến thể.");

    private static ObjectResult SkuTaken(string sku) =>
        ApiProblem.Create(StatusCodes.Status409Conflict, "SKU_TAKEN", $"Mã SKU \"{sku}\" đã tồn tại.");

    private static ObjectResult InvalidField(string field, string message) =>
        ApiProblem.Create(StatusCodes.Status400BadRequest, "VALIDATION_ERROR", message,
            new Dictionary<string, string[]> { [field] = [message] });
}
