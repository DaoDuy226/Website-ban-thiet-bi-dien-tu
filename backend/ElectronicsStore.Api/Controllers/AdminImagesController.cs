using System.ComponentModel.DataAnnotations;
using ElectronicsStore.Api.Common;
using ElectronicsStore.Api.Data;
using ElectronicsStore.Api.Dtos.Catalog;
using ElectronicsStore.Api.Entities;
using ElectronicsStore.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ElectronicsStore.Api.Controllers;

/// <summary>Form gửi lên khi upload nhiều ảnh (multipart/form-data, tên trường "files").</summary>
public sealed class UploadImagesRequest
{
    [Required(ErrorMessage = "Vui lòng chọn ít nhất một ảnh.")]
    public List<IFormFile> Files { get; set; } = [];
}

/// <summary>Form gửi lên khi upload một ảnh (tên trường "file").</summary>
public sealed class UploadImageRequest
{
    [Required(ErrorMessage = "Vui lòng chọn ảnh.")]
    public IFormFile File { get; set; } = null!;
}

public record UploadedImageDto(string Path, string Url);

public record ThumbnailDto(string? ThumbnailUrl);

/// <summary>Upload, xóa ảnh sản phẩm và chọn ảnh đại diện. Chỉ Admin.</summary>
[ApiController]
[Route("api/admin")]
[Authorize(Roles = AppRoles.Admin)]
[Produces("application/json")]
public sealed class AdminImagesController(
    AppDbContext db, IImageStorage storage, ImageReferences imageRefs) : ControllerBase
{
    private static readonly HashSet<string> AllowedFolders = ["brands", "variants", "banners", "misc"];

    /// <summary>
    /// Thêm ảnh vào gallery của sản phẩm (tối đa 10 ảnh / lần, mỗi ảnh ≤ 5 MB, JPG/PNG/WEBP).
    /// Sản phẩm chưa có ảnh đại diện thì ảnh đầu tiên thành ảnh đại diện. Trả về toàn bộ gallery sau khi thêm.
    /// </summary>
    [HttpPost("products/{productId:int}/images")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(60 * 1024 * 1024)]
    [ProducesResponseType<IReadOnlyList<ProductImageDto>>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UploadProductImages(int productId, [FromForm] UploadImagesRequest request, CancellationToken ct)
    {
        using var imageLock = await imageRefs.LockAsync(ct);
        var product = await db.Products.FirstOrDefaultAsync(p => p.Id == productId, ct);
        if (product is null)
        {
            return ProductNotFound();
        }

        if (request.Files.Count == 0 || request.Files.Count > ImageUploadRules.MaxFilesPerRequest)
        {
            return ApiProblem.Create(StatusCodes.Status400BadRequest, "INVALID_IMAGE",
                $"Mỗi lần chọn từ 1 đến {ImageUploadRules.MaxFilesPerRequest} ảnh.");
        }

        foreach (var file in request.Files)
        {
            var error = await ImageUploadRules.ValidateAsync(file, ct);
            if (error is not null)
            {
                return ApiProblem.Create(StatusCodes.Status400BadRequest, "INVALID_IMAGE", error);
            }
        }

        var nextOrder = (await db.ProductImages
            .Where(i => i.ProductId == productId)
            .MaxAsync(i => (int?)i.SortOrder, ct) ?? -1) + 1;

        var savedPaths = new List<string>();
        try
        {
            foreach (var file in request.Files)
            {
                var path = await storage.SaveAsync(file, "products", ct);
                savedPaths.Add(path);
                db.ProductImages.Add(new ProductImage { ProductId = productId, Url = path, SortOrder = nextOrder++ });
            }

            if (string.IsNullOrWhiteSpace(product.ThumbnailUrl))
            {
                product.ThumbnailUrl = savedPaths[0];
            }
            product.UpdatedAt = DateTime.UtcNow;

            await db.SaveChangesAsync(ct);
        }
        catch (Exception ex)
        {
            // Lưu DB lỗi thì xóa các file vừa ghi để không sót file rác (lỗi khi dọn chỉ ghi log, không che lỗi gốc)
            await imageRefs.CleanupAsync(savedPaths, ImageReferences.ProductFolders);

            // Sản phẩm vừa bị xóa trong lúc upload
            if (ex is DbUpdateException && !await db.Products.AsNoTracking().AnyAsync(p => p.Id == productId, ct))
            {
                return ProductNotFound();
            }
            throw;
        }

        return StatusCode(StatusCodes.Status201Created, await LoadGalleryAsync(productId, ct));
    }

    /// <summary>Xóa một ảnh khỏi gallery. Nếu đó là ảnh đại diện thì lấy ảnh kế tiếp làm đại diện.</summary>
    [HttpDelete("products/{productId:int}/images/{imageId:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteProductImage(int productId, int imageId, CancellationToken ct)
    {
        using var imageLock = await imageRefs.LockAsync(ct);
        var image = await db.ProductImages
            .Include(i => i.Product)
            .FirstOrDefaultAsync(i => i.Id == imageId && i.ProductId == productId, ct);
        if (image is null)
        {
            return ImageNotFound();
        }

        var product = image.Product;
        db.ProductImages.Remove(image);

        if (ImageUrlPolicy.IsSameImage(product.ThumbnailUrl, image.Url))
        {
            product.ThumbnailUrl = await db.ProductImages
                .Where(i => i.ProductId == productId && i.Id != imageId)
                .OrderBy(i => i.SortOrder).ThenBy(i => i.Id)
                .Select(i => i.Url)
                .FirstOrDefaultAsync(ct);
        }
        product.UpdatedAt = DateTime.UtcNow;

        if (!await TrySaveAsync(ct))
        {
            return ImageNotFound();
        }
        // Xóa file sau khi DB đã lưu xong, và chỉ khi không còn bản ghi nào dùng
        await imageRefs.CleanupAsync([image.Url], ImageReferences.ProductFolders);

        return NoContent();
    }

    /// <summary>Chọn một ảnh trong gallery làm ảnh đại diện (ThumbnailUrl) của sản phẩm.</summary>
    [HttpPut("products/{productId:int}/images/{imageId:int}/thumbnail")]
    [ProducesResponseType<ThumbnailDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> SetThumbnail(int productId, int imageId, CancellationToken ct)
    {
        using var imageLock = await imageRefs.LockAsync(ct);
        var image = await db.ProductImages
            .Include(i => i.Product)
            .FirstOrDefaultAsync(i => i.Id == imageId && i.ProductId == productId, ct);
        if (image is null)
        {
            return ImageNotFound();
        }

        var oldThumbnail = image.Product.ThumbnailUrl;
        image.Product.ThumbnailUrl = image.Url;
        image.Product.UpdatedAt = DateTime.UtcNow;
        if (!await TrySaveAsync(ct))
        {
            return ImageNotFound();
        }

        if (oldThumbnail != image.Url)
        {
            // Ảnh đại diện cũ có thể là file upload riêng, không nằm trong gallery
            await imageRefs.CleanupAsync([oldThumbnail], ImageReferences.ProductFolders);
        }

        return Ok(new ThumbnailDto(Request.ToAbsoluteUrl(image.Url)));
    }

    /// <summary>
    /// Upload một ảnh lẻ (logo hãng, ảnh biến thể, banner...). Trả về Path để gửi kèm khi tạo/sửa
    /// (ví dụ LogoUrl, ImageUrl) và Url đầy đủ để xem trước.
    /// folder: brands | variants | banners | misc
    /// </summary>
    [HttpPost("uploads/images")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(6 * 1024 * 1024)]
    [ProducesResponseType<UploadedImageDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> UploadSingle([FromQuery] string folder, [FromForm] UploadImageRequest request, CancellationToken ct)
    {
        if (!AllowedFolders.Contains(folder))
        {
            return ApiProblem.Create(StatusCodes.Status400BadRequest, "INVALID_FOLDER",
                "Thư mục chỉ được là brands, variants, banners hoặc misc.");
        }

        var error = await ImageUploadRules.ValidateAsync(request.File, ct);
        if (error is not null)
        {
            return ApiProblem.Create(StatusCodes.Status400BadRequest, "INVALID_IMAGE", error);
        }

        var path = await storage.SaveAsync(request.File, folder, ct);
        return StatusCode(StatusCodes.Status201Created, new UploadedImageDto(path, Request.ToAbsoluteUrl(path)!));
    }

    /// <summary>Lưu thay đổi. Trả về false nếu ảnh hoặc sản phẩm vừa bị xóa bởi request khác.</summary>
    private async Task<bool> TrySaveAsync(CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateConcurrencyException)
        {
            return false;
        }
    }

    private async Task<List<ProductImageDto>> LoadGalleryAsync(int productId, CancellationToken ct)
    {
        var images = await db.ProductImages
            .AsNoTracking()
            .Where(i => i.ProductId == productId)
            .OrderBy(i => i.SortOrder).ThenBy(i => i.Id)
            .ToListAsync(ct);

        return images.Select(i => new ProductImageDto(i.Id, Request.ToAbsoluteUrl(i.Url)!, i.SortOrder)).ToList();
    }

    private static ObjectResult ProductNotFound() =>
        ApiProblem.Create(StatusCodes.Status404NotFound, "PRODUCT_NOT_FOUND", "Không tìm thấy sản phẩm.");

    private static ObjectResult ImageNotFound() =>
        ApiProblem.Create(StatusCodes.Status404NotFound, "IMAGE_NOT_FOUND", "Không tìm thấy ảnh.");
}
