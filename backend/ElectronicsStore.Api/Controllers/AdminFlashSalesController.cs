using ElectronicsStore.Api.Common;
using ElectronicsStore.Api.Data;
using ElectronicsStore.Api.Dtos.Marketing;
using ElectronicsStore.Api.Entities;
using ElectronicsStore.Api.Services.Marketing;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using System.Data;
using System.Globalization;

namespace ElectronicsStore.Api.Controllers;

/// <summary>Quản lý đợt flash sale: tạo, sửa, bật/tắt, xóa, thêm/bớt biến thể. Admin hoặc Marketing.</summary>
[ApiController]
[Route("api/admin/flash-sales")]
[Authorize(Roles = AppRoles.AdminOrMarketing)]
[Produces("application/json")]
public sealed class AdminFlashSalesController(AppDbContext db) : ControllerBase
{
    private const string OverlapLockResource = SqlAppLock.FlashSales;
    private const int OverlapLockTimeoutMilliseconds = 15000;

    /// <summary>Danh sách đợt, mới nhất trước. status: all | running | upcoming | ended | inactive</summary>
    [HttpGet]
    [ProducesResponseType<FlashSaleListResponse>(StatusCodes.Status200OK)]
    public async Task<ActionResult<FlashSaleListResponse>> GetAll([FromQuery] FlashSaleListQuery query, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var sales = db.FlashSales.AsNoTracking();

        sales = query.Status switch
        {
            FlashSaleMapper.Running => sales.Where(s => s.IsActive && s.StartsAt <= now && s.EndsAt > now),
            FlashSaleMapper.Upcoming => sales.Where(s => s.IsActive && s.StartsAt > now),
            FlashSaleMapper.Ended => sales.Where(s => s.EndsAt <= now),
            FlashSaleMapper.Inactive => sales.Where(s => !s.IsActive && s.EndsAt > now),
            _ => sales
        };

        var totalCount = await sales.CountAsync(ct);
        var totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)query.PageSize));
        var page = Math.Min(query.Page, totalPages);

        var rows = await sales
            .OrderByDescending(s => s.StartsAt).ThenByDescending(s => s.Id)
            .Skip((page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(s => new
            {
                Sale = s,
                ItemCount = s.Items.Count,
                TotalQuantity = s.Items.Sum(i => (int?)i.Quantity) ?? 0,
                TotalSold = s.Items.Sum(i => (int?)i.SoldCount) ?? 0
            })
            .ToListAsync(ct);

        var items = rows.Select(r => new FlashSaleSummaryDto(
                r.Sale.Id,
                r.Sale.Name,
                FlashSalePricing.AsUtc(r.Sale.StartsAt),
                FlashSalePricing.AsUtc(r.Sale.EndsAt),
                r.Sale.IsActive,
                FlashSaleMapper.StatusOf(r.Sale, now),
                r.ItemCount,
                r.TotalQuantity,
                r.TotalSold))
            .ToList();

        return Ok(new FlashSaleListResponse(page, query.PageSize, totalCount, totalPages, items));
    }

    /// <summary>Chi tiết một đợt kèm các biến thể, giá sale, số suất đã bán và còn lại.</summary>
    [HttpGet("{id:int}")]
    [ProducesResponseType<FlashSaleDetailDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(int id, CancellationToken ct)
    {
        var sale = await LoadAsync(id, tracking: false, ct);
        return sale is null ? FlashSaleNotFound() : Ok(FlashSaleMapper.ToDetailDto(sale, DateTime.UtcNow, Request));
    }

    /// <summary>
    /// Tạo đợt flash sale, có thể kèm luôn danh sách biến thể.
    /// Kiểm tra: kết thúc sau bắt đầu và sau hiện tại; giá sale nhỏ hơn giá gốc;
    /// một biến thể không nằm trong 2 đợt đang bật có thời gian chồng nhau.
    /// </summary>
    [HttpPost]
    [ProducesResponseType<FlashSaleDetailDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Create(CreateFlashSaleRequest request, CancellationToken ct)
    {
        var startsAt = request.StartsAt!.Value.UtcDateTime;
        var endsAt = request.EndsAt!.Value.UtcDateTime;

        var timeError = ValidateTime(startsAt, endsAt, requireFuture: true);
        if (timeError is not null)
        {
            return timeError;
        }

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        try
        {
            var lockResult = await AcquireOverlapLockAsync(ct);
            if (lockResult < 0)
            {
                return await RollbackAndReturnAsync(transaction, OverlapLockUnavailable());
            }

            var (_, itemsError) = await ValidateItemsAsync(request.Items, ct);
            if (itemsError is not null)
            {
                return await RollbackAndReturnAsync(transaction, itemsError);
            }

            if (request.IsActive)
            {
                var overlap = await FindOverlapAsync(0, request.Items.Select(i => i.VariantId), startsAt, endsAt, ct);
                if (overlap is not null)
                {
                    return await RollbackAndReturnAsync(transaction, overlap);
                }
            }

            var sale = new FlashSale
            {
                Name = request.Name.Trim(),
                StartsAt = startsAt,
                EndsAt = endsAt,
                IsActive = request.IsActive,
                Items = request.Items.Select(i => new FlashSaleItem
                {
                    ProductVariantId = i.VariantId,
                    SalePrice = i.SalePrice,
                    Quantity = i.Quantity
                }).ToList()
            };
            db.FlashSales.Add(sale);
            await db.SaveChangesAsync(ct);
            var created = await LoadAsync(sale.Id, tracking: false, ct);
            var response = FlashSaleMapper.ToDetailDto(created!, DateTime.UtcNow, Request);
            await transaction.CommitAsync(ct);
            return StatusCode(StatusCodes.Status201Created, response);
        }
        catch (DbUpdateException ex) when (DbErrors.Violates(ex, DbErrors.FlashSaleItemVariant))
        {
            return await RollbackAndReturnAsync(transaction, VariantDeleted());
        }
        catch (Exception exception)
        {
            await RollbackAndRethrowAsync(transaction, exception);
            throw;
        }
    }

    /// <summary>Sửa tên, thời gian, bật/tắt. Đợt đã kết thúc vẫn sửa được tên.</summary>
    [HttpPut("{id:int}")]
    [ProducesResponseType<FlashSaleDetailDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Update(int id, UpdateFlashSaleRequest request, CancellationToken ct)
    {
        var startsAt = request.StartsAt!.Value.UtcDateTime;
        var endsAt = request.EndsAt!.Value.UtcDateTime;
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        try
        {
            var lockResult = await AcquireOverlapLockAsync(ct);
            if (lockResult < 0)
            {
                return await RollbackAndReturnAsync(transaction, OverlapLockUnavailable());
            }

            var sale = await LoadAsync(id, tracking: true, ct);
            if (sale is null)
            {
                return await RollbackAndReturnAsync(transaction, FlashSaleNotFound());
            }

            var timeChanged = startsAt != sale.StartsAt || endsAt != sale.EndsAt;
            var timeError = ValidateTime(startsAt, endsAt, requireFuture: timeChanged);
            if (timeError is not null)
            {
                return await RollbackAndReturnAsync(transaction, timeError);
            }

            if (request.IsActive && !sale.IsActive && FindInvalidPrice(sale) is { } invalid)
            {
                return await RollbackAndReturnAsync(transaction, PriceTooHigh(invalid));
            }

            if (request.IsActive && (timeChanged || !sale.IsActive))
            {
                var overlap = await FindOverlapAsync(
                    sale.Id, sale.Items.Select(i => i.ProductVariantId), startsAt, endsAt, ct);
                if (overlap is not null)
                {
                    return await RollbackAndReturnAsync(transaction, overlap);
                }
            }

            sale.Name = request.Name.Trim();
            sale.StartsAt = startsAt;
            sale.EndsAt = endsAt;
            sale.IsActive = request.IsActive;
            sale.UpdatedAt = DateTime.UtcNow;
            await db.SaveChangesAsync(ct);
            var response = FlashSaleMapper.ToDetailDto(sale, DateTime.UtcNow, Request);
            await transaction.CommitAsync(ct);

            return Ok(response);
        }
        catch (DbUpdateConcurrencyException)
        {
            return await RollbackAndReturnAsync(transaction, FlashSaleNotFound());   // vừa bị xóa
        }
        catch (Exception exception)
        {
            await RollbackAndRethrowAsync(transaction, exception);
            throw;
        }
    }

    /// <summary>Bật hoặc tắt nhanh một đợt.</summary>
    [HttpPut("{id:int}/active")]
    [ProducesResponseType<FlashSaleDetailDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> SetActive(int id, SetFlashSaleActiveRequest request, CancellationToken ct)
    {
        var isActive = request.IsActive!.Value;
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        try
        {
            var lockResult = await AcquireOverlapLockAsync(ct);
            if (lockResult < 0)
            {
                return await RollbackAndReturnAsync(transaction, OverlapLockUnavailable());
            }

            var sale = await LoadAsync(id, tracking: true, ct);
            if (sale is null)
            {
                return await RollbackAndReturnAsync(transaction, FlashSaleNotFound());
            }

            if (isActive && !sale.IsActive)
            {
                if (FindInvalidPrice(sale) is { } invalid)
                {
                    return await RollbackAndReturnAsync(transaction, PriceTooHigh(invalid));
                }

                var overlap = await FindOverlapAsync(
                    sale.Id, sale.Items.Select(i => i.ProductVariantId), sale.StartsAt, sale.EndsAt, ct);
                if (overlap is not null)
                {
                    return await RollbackAndReturnAsync(transaction, overlap);
                }
            }

            sale.IsActive = isActive;
            sale.UpdatedAt = DateTime.UtcNow;
            await db.SaveChangesAsync(ct);
            var response = FlashSaleMapper.ToDetailDto(sale, DateTime.UtcNow, Request);
            await transaction.CommitAsync(ct);

            return Ok(response);
        }
        catch (DbUpdateConcurrencyException)
        {
            return await RollbackAndReturnAsync(transaction, FlashSaleNotFound());   // vừa bị xóa
        }
        catch (Exception exception)
        {
            await RollbackAndRethrowAsync(transaction, exception);
            throw;
        }
    }

    /// <summary>Xóa đợt. Đợt đã bán được suất nào thì không xóa (giữ số liệu thống kê), hãy tắt đợt.</summary>
    [HttpDelete("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var sale = await db.FlashSales.Include(s => s.Items).FirstOrDefaultAsync(s => s.Id == id, ct);
        if (sale is null)
        {
            return FlashSaleNotFound();
        }

        var itemIds = sale.Items.Select(item => item.Id).ToArray();
        if (itemIds.Length > 0
            && await db.OrderItems.AnyAsync(i => i.FlashSaleItemId.HasValue
                                                 && itemIds.Contains(i.FlashSaleItemId.Value), ct))
        {
            return ApiProblem.Create(StatusCodes.Status409Conflict, "FLASH_SALE_HAS_ORDER_HISTORY",
                "Đợt Flash Sale có OrderItem tham chiếu nên không thể xóa.");
        }

        if (sale.Items.Any(i => i.SoldCount > 0))
        {
            return ApiProblem.Create(StatusCodes.Status409Conflict, "FLASH_SALE_HAS_SALES",
                "Đợt flash sale đã có đơn hàng nên không thể xóa. Hãy tắt đợt này.");
        }

        db.FlashSales.Remove(sale);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            return FlashSaleChanged();
        }
        catch (DbUpdateException ex) when (IsOrderHistoryForeignKeyViolation(ex))
        {
            return ApiProblem.Create(StatusCodes.Status409Conflict, "FLASH_SALE_HAS_ORDER_HISTORY",
                "Đợt Flash Sale vừa được OrderItem tham chiếu nên không thể xóa.");
        }
        return NoContent();
    }

    /// <summary>Thêm biến thể vào đợt. Biến thể đã có thì cập nhật giá sale và số suất.</summary>
    [HttpPost("{id:int}/items")]
    [ProducesResponseType<FlashSaleDetailDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> UpsertItems(int id, UpsertFlashSaleItemsRequest request, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        try
        {
            var lockResult = await AcquireOverlapLockAsync(ct);
            if (lockResult < 0)
            {
                return await RollbackAndReturnAsync(transaction, OverlapLockUnavailable());
            }

            var sale = await LoadAsync(id, tracking: true, ct);
            if (sale is null)
            {
                return await RollbackAndReturnAsync(transaction, FlashSaleNotFound());
            }

            var (_, itemsError) = await ValidateItemsAsync(request.Items, ct);
            if (itemsError is not null)
            {
                return await RollbackAndReturnAsync(transaction, itemsError);
            }

            if (sale.IsActive)
            {
                var overlap = await FindOverlapAsync(
                    sale.Id, request.Items.Select(i => i.VariantId), sale.StartsAt, sale.EndsAt, ct);
                if (overlap is not null)
                {
                    return await RollbackAndReturnAsync(transaction, overlap);
                }
            }

            foreach (var input in request.Items)
            {
                var existing = sale.Items.FirstOrDefault(i => i.ProductVariantId == input.VariantId);
                if (existing is null)
                {
                    sale.Items.Add(new FlashSaleItem
                    {
                        ProductVariantId = input.VariantId,
                        SalePrice = input.SalePrice,
                        Quantity = input.Quantity
                    });
                    continue;
                }

                if (input.Quantity < existing.SoldCount)
                {
                    return await RollbackAndReturnAsync(transaction, QuantityTooLow(existing.SoldCount));
                }
                existing.SalePrice = input.SalePrice;
                existing.Quantity = input.Quantity;
            }

            sale.UpdatedAt = DateTime.UtcNow;
            await db.SaveChangesAsync(ct);
            var reloaded = await LoadAsync(id, tracking: false, ct);
            var response = FlashSaleMapper.ToDetailDto(reloaded!, DateTime.UtcNow, Request);
            await transaction.CommitAsync(ct);
            return Ok(response);
        }
        catch (DbUpdateException ex) when (DbErrors.Violates(ex, DbErrors.FlashSaleItemVariant))
        {
            return await RollbackAndReturnAsync(transaction, VariantDeleted());
        }
        catch (DbUpdateConcurrencyException)
        {
            return await RollbackAndReturnAsync(transaction, FlashSaleChanged());
        }
        catch (DbUpdateException ex) when (IsSoldCountCheckViolation(ex))
        {
            await transaction.RollbackAsync(CancellationToken.None);
            return ApiProblem.Create(StatusCodes.Status409Conflict, "FLASH_SALE_QUANTITY_CHANGED",
                "Số suất đã bán thay đổi trong lúc cập nhật. Hãy tải lại Flash Sale trước khi thử lại.");
        }
        catch (Exception exception)
        {
            await RollbackAndRethrowAsync(transaction, exception);
            throw;
        }
    }

    /// <summary>Sửa giá sale, số suất của một biến thể trong đợt. Số suất không được nhỏ hơn số đã bán.</summary>
    [HttpPut("{id:int}/items/{itemId:int}")]
    [ProducesResponseType<FlashSaleDetailDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> UpdateItem(int id, int itemId, UpdateFlashSaleItemRequest request, CancellationToken ct)
    {
        // Cùng khóa với việc đổi giá biến thể, để giá sale không vượt giá bán vừa được sửa
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        if (await AcquireOverlapLockAsync(ct) < 0)
        {
            return OverlapLockUnavailable();
        }

        var sale = await LoadAsync(id, tracking: true, ct);
        var item = sale?.Items.FirstOrDefault(i => i.Id == itemId);
        if (sale is null || item is null)
        {
            return ItemNotFound();
        }

        if (request.SalePrice >= item.ProductVariant.Price)
        {
            return PriceTooHigh(item.ProductVariant);
        }

        if (request.Quantity < item.SoldCount)
        {
            return QuantityTooLow(item.SoldCount);
        }

        item.SalePrice = request.SalePrice;
        item.Quantity = request.Quantity;
        sale.UpdatedAt = DateTime.UtcNow;
        try
        {
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            return ItemNotFound();   // vừa bị xóa
        }
        catch (DbUpdateException ex) when (IsSoldCountCheckViolation(ex))
        {
            return ApiProblem.Create(StatusCodes.Status409Conflict, "FLASH_SALE_QUANTITY_CHANGED",
                "Số suất đã bán thay đổi trong lúc cập nhật. Hãy tải lại Flash Sale trước khi thử lại.");
        }

        return Ok(FlashSaleMapper.ToDetailDto(sale, DateTime.UtcNow, Request));
    }

    /// <summary>Bỏ một biến thể khỏi đợt. Biến thể đã bán được suất nào thì không bỏ được.</summary>
    [HttpDelete("{id:int}/items/{itemId:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> DeleteItem(int id, int itemId, CancellationToken ct)
    {
        var item = await db.FlashSaleItems.FirstOrDefaultAsync(i => i.Id == itemId && i.FlashSaleId == id, ct);
        if (item is null)
        {
            return ItemNotFound();
        }

        if (await db.OrderItems.AnyAsync(i => i.FlashSaleItemId == itemId, ct))
        {
            return ApiProblem.Create(StatusCodes.Status409Conflict, "FLASH_SALE_ITEM_HAS_ORDER_HISTORY",
                "FlashSaleItem có OrderItem tham chiếu nên không thể xóa.");
        }

        if (item.SoldCount > 0)
        {
            return ApiProblem.Create(StatusCodes.Status409Conflict, "FLASH_SALE_ITEM_HAS_SALES",
                "Biến thể này đã bán được suất flash sale nên không thể bỏ khỏi đợt. Hãy giảm số suất hoặc tắt đợt.");
        }

        db.FlashSaleItems.Remove(item);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            return ItemNotFound();   // vừa bị xóa
        }
        catch (DbUpdateException ex) when (IsOrderHistoryForeignKeyViolation(ex))
        {
            return ApiProblem.Create(StatusCodes.Status409Conflict, "FLASH_SALE_ITEM_HAS_ORDER_HISTORY",
                "FlashSaleItem vừa được OrderItem tham chiếu nên không thể xóa.");
        }
        return NoContent();
    }

    // ===== Hàm phụ =====

    private Task<FlashSale?> LoadAsync(int id, bool tracking, CancellationToken ct)
    {
        var query = db.FlashSales
            .Include(s => s.Items).ThenInclude(i => i.ProductVariant).ThenInclude(v => v.Product)
            .AsSplitQuery();
        return (tracking ? query : query.AsNoTracking()).FirstOrDefaultAsync(s => s.Id == id, ct);
    }

    private async Task<int> AcquireOverlapLockAsync(CancellationToken ct)
    {
        var transaction = db.Database.CurrentTransaction
            ?? throw new InvalidOperationException("The Flash Sale overlap lock requires an active transaction.");
        var connection = db.Database.GetDbConnection();
        await using var command = connection.CreateCommand();
        command.Transaction = transaction.GetDbTransaction();
        command.CommandTimeout = 20;
        command.CommandText = """
            DECLARE @result int;
            EXEC @result = sys.sp_getapplock
                @Resource = @resource,
                @LockMode = N'Exclusive',
                @LockOwner = N'Transaction',
                @LockTimeout = @lockTimeout,
                @DbPrincipal = N'public';
            SELECT @result;
            """;
        command.Parameters.Add(new SqlParameter("@resource", SqlDbType.NVarChar, 255)
        {
            Value = OverlapLockResource
        });
        command.Parameters.Add(new SqlParameter("@lockTimeout", SqlDbType.Int)
        {
            Value = OverlapLockTimeoutMilliseconds
        });

        object? rawResult;
        try
        {
            rawResult = await command.ExecuteScalarAsync(ct);
        }
        catch (SqlException exception) when (exception.Number == 1205)
        {
            // SQL Server reports a deadlock victim as applock result -3 in the usual case;
            // preserve a direct 1205 from this lock request as the same non-acquired result.
            return -3;
        }

        if (rawResult is null or DBNull)
        {
            throw new InvalidOperationException("SQL Server returned no result for sp_getapplock.");
        }

        var result = Convert.ToInt32(rawResult, CultureInfo.InvariantCulture);
        if (result == -2 && ct.IsCancellationRequested)
        {
            throw new OperationCanceledException("Flash Sale overlap lock acquisition was cancelled.", ct);
        }
        if (result == -999)
        {
            throw new InvalidOperationException("SQL Server rejected the Flash Sale overlap lock request.");
        }

        return result;
    }

    private static async Task<IActionResult> RollbackAndReturnAsync(
        IDbContextTransaction transaction,
        IActionResult result)
    {
        await transaction.RollbackAsync(CancellationToken.None);
        return result;
    }

    private static async Task RollbackAndRethrowAsync(
        IDbContextTransaction transaction,
        Exception operationException)
    {
        try
        {
            await transaction.RollbackAsync(CancellationToken.None);
        }
        catch (Exception rollbackException)
        {
            throw new AggregateException(
                "The Flash Sale operation failed and its transaction rollback also failed.",
                operationException,
                rollbackException);
        }
    }

    private static ObjectResult OverlapLockUnavailable() =>
        ApiProblem.Create(StatusCodes.Status503ServiceUnavailable,
            "FLASH_SALE_OVERLAP_LOCK_UNAVAILABLE",
            "Flash Sale availability could not be checked safely. Please retry the request.");

    private static ObjectResult? ValidateTime(DateTime startsAt, DateTime endsAt, bool requireFuture)
    {
        if (endsAt <= startsAt)
        {
            return ApiProblem.Create(StatusCodes.Status400BadRequest, "FLASH_SALE_TIME_INVALID",
                "Thời gian kết thúc phải sau thời gian bắt đầu.");
        }

        if (requireFuture && endsAt <= DateTime.UtcNow)
        {
            return ApiProblem.Create(StatusCodes.Status400BadRequest, "FLASH_SALE_TIME_INVALID",
                "Thời gian kết thúc phải ở tương lai.");
        }

        return null;
    }

    /// <summary>Biến thể phải tồn tại, đang bán, không trùng trong danh sách, giá sale nhỏ hơn giá gốc.</summary>
    private async Task<(Dictionary<int, ProductVariant> Variants, ObjectResult? Error)> ValidateItemsAsync(
        List<FlashSaleItemInput> items, CancellationToken ct)
    {
        var empty = new Dictionary<int, ProductVariant>();

        var duplicate = items.GroupBy(i => i.VariantId).FirstOrDefault(g => g.Count() > 1);
        if (duplicate is not null)
        {
            return (empty, ApiProblem.Create(StatusCodes.Status400BadRequest, "FLASH_SALE_DUPLICATE_VARIANT",
                $"Biến thể id {duplicate.Key} bị chọn 2 lần."));
        }

        var ids = items.Select(i => i.VariantId).ToList();
        var variants = await db.ProductVariants
            .AsNoTracking()
            .Include(v => v.Product).ThenInclude(p => p.Category)
            .Where(v => ids.Contains(v.Id))
            .ToDictionaryAsync(v => v.Id, ct);

        foreach (var input in items)
        {
            if (!variants.TryGetValue(input.VariantId, out var variant))
            {
                return (empty, ApiProblem.Create(StatusCodes.Status404NotFound, "VARIANT_NOT_FOUND",
                    $"Không tìm thấy biến thể id {input.VariantId}."));
            }

            if (!IsSellable(variant))
            {
                return (empty, ApiProblem.Create(StatusCodes.Status400BadRequest, "VARIANT_INACTIVE",
                    $"{variant.Product.Name} ({variant.Name}) đang ẩn hoặc thuộc danh mục đang ẩn nên không thể đưa vào flash sale."));
            }

            if (input.SalePrice >= variant.Price)
            {
                return (empty, PriceTooHigh(variant));
            }
        }

        return (variants, null);
    }

    /// <summary>Biến thể, sản phẩm và danh mục đều đang bật. Cần Include Product → Category.</summary>
    internal static bool IsSellable(ProductVariant variant) =>
        variant.IsActive && variant.Product.IsActive && variant.Product.Category.IsActive;

    /// <summary>
    /// Một biến thể không được nằm trong 2 đợt đang bật có thời gian chồng nhau,
    /// nếu không sẽ không biết áp giá sale nào. Đợt đang tắt thì không tính.
    /// </summary>
    private async Task<ObjectResult?> FindOverlapAsync(
        int excludeFlashSaleId, IEnumerable<int> variantIds, DateTime startsAt, DateTime endsAt, CancellationToken ct)
    {
        var ids = variantIds.Distinct().ToList();
        if (ids.Count == 0)
        {
            return null;
        }

        var conflict = await db.FlashSaleItems
            .AsNoTracking()
            .Where(i => ids.Contains(i.ProductVariantId)
                        && i.FlashSaleId != excludeFlashSaleId
                        && i.FlashSale.IsActive
                        && i.FlashSale.StartsAt < endsAt
                        && startsAt < i.FlashSale.EndsAt)
            .Select(i => new
            {
                ProductName = i.ProductVariant.Product.Name,
                VariantName = i.ProductVariant.Name,
                SaleName = i.FlashSale.Name
            })
            .FirstOrDefaultAsync(ct);

        return conflict is null
            ? null
            : ApiProblem.Create(StatusCodes.Status409Conflict, "FLASH_SALE_OVERLAP",
                $"{conflict.ProductName} ({conflict.VariantName}) đã nằm trong đợt \"{conflict.SaleName}\" có thời gian chồng nhau.");
    }

    /// <summary>Đợt đang tắt thì giá bán có thể đã giảm xuống dưới giá sale, nên phải kiểm tra lại lúc bật.</summary>
    internal static ProductVariant? FindInvalidPrice(FlashSale sale) =>
        sale.Items.FirstOrDefault(i => i.SalePrice >= i.ProductVariant.Price)?.ProductVariant;

    private static ObjectResult VariantDeleted() =>
        ApiProblem.Create(StatusCodes.Status404NotFound, "VARIANT_NOT_FOUND",
            "Một biến thể trong danh sách vừa bị xóa. Hãy tải lại trang.");

    private static ObjectResult FlashSaleChanged() =>
        ApiProblem.Create(StatusCodes.Status409Conflict, "FLASH_SALE_CHANGED",
            "Đợt flash sale vừa được người khác cập nhật. Hãy tải lại rồi thử lại.");

    private static ObjectResult PriceTooHigh(ProductVariant variant) =>
        ApiProblem.Create(StatusCodes.Status400BadRequest, "FLASH_SALE_PRICE_INVALID",
            $"Giá sale của {variant.Product.Name} ({variant.Name}) phải nhỏ hơn giá gốc {variant.Price:N0} đ.");

    private static ObjectResult QuantityTooLow(int soldCount) =>
        ApiProblem.Create(StatusCodes.Status400BadRequest, "FLASH_SALE_QUANTITY_TOO_LOW",
            $"Số suất không được nhỏ hơn số đã bán ({soldCount}).");

    private static bool IsSoldCountCheckViolation(DbUpdateException exception) =>
        exception.GetBaseException() is SqlException sqlException
        && sqlException.Number == 547
        && sqlException.Message.Contains("CK_FlashSaleItems_SoldCount", StringComparison.OrdinalIgnoreCase);

    private static bool IsOrderHistoryForeignKeyViolation(DbUpdateException exception) =>
        exception.GetBaseException() is SqlException sqlException
        && sqlException.Number == 547
        && sqlException.Message.Contains(
            "FK_OrderItems_FlashSaleItems_FlashSaleItemId",
            StringComparison.OrdinalIgnoreCase);

    private static ObjectResult FlashSaleNotFound() =>
        ApiProblem.Create(StatusCodes.Status404NotFound, "FLASH_SALE_NOT_FOUND", "Không tìm thấy đợt flash sale.");

    private static ObjectResult ItemNotFound() =>
        ApiProblem.Create(StatusCodes.Status404NotFound, "FLASH_SALE_ITEM_NOT_FOUND",
            "Không tìm thấy biến thể trong đợt flash sale.");
}
