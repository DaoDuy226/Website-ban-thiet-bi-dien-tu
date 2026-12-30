using ElectronicsStore.Api.Common;
using ElectronicsStore.Api.Dtos.Chat;
using ElectronicsStore.Api.Services.Chat;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace ElectronicsStore.Api.Controllers;

/// <summary>
/// Trợ lý tư vấn thiết bị (Gemini). Không cần đăng nhập, không đọc tồn kho/đơn hàng/hồ sơ.
/// Khóa Gemini chỉ nằm ở backend.
/// </summary>
[ApiController]
[Route("api/chat")]
[AllowAnonymous]
[EnableRateLimiting(ChatServiceCollectionExtensions.ChatRateLimitPolicy)]
public class ChatController(IChatService chat) : ControllerBase
{
    /// <summary>Gửi câu hỏi kèm lịch sử (tối đa 20 tin), nhận câu trả lời.</summary>
    [HttpPost]
    [ProducesResponseType(typeof(ChatResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType(StatusCodes.Status502BadGateway)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    [ProducesResponseType(StatusCodes.Status504GatewayTimeout)]
    public async Task<IActionResult> Post([FromBody] ChatRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Message))
            return ApiProblem.Create(StatusCodes.Status400BadRequest, "VALIDATION_ERROR",
                "Vui lòng nhập câu hỏi.",
                new Dictionary<string, string[]> { ["message"] = ["Vui lòng nhập câu hỏi."] });

        if (request.History is not null && request.History.Any(item => item is null))
            return ApiProblem.Create(StatusCodes.Status400BadRequest, "VALIDATION_ERROR",
                "Lịch sử hội thoại có tin nhắn rỗng.",
                new Dictionary<string, string[]> { ["history"] = ["Lịch sử hội thoại có tin nhắn rỗng."] });

        try
        {
            var reply = await chat.GetReplyAsync(request, cancellationToken);
            return Ok(new ChatResponse(reply));
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Khách đóng khung chat hoặc rời trang, không còn ai nhận câu trả lời. Không phải lỗi server.
            return StatusCode(StatusCodes.Status499ClientClosedRequest);
        }
        catch (ChatServiceException ex)
        {
            return ex.Failure switch
            {
                ChatFailure.NotConfigured => ApiProblem.Create(StatusCodes.Status503ServiceUnavailable,
                    "CHAT_NOT_CONFIGURED", "Trợ lý tư vấn chưa được cấu hình. Vui lòng thử lại sau."),
                ChatFailure.InvalidApiKey => ApiProblem.Create(StatusCodes.Status503ServiceUnavailable,
                    "CHAT_INVALID_KEY", "Trợ lý tư vấn đang gặp sự cố cấu hình. Vui lòng thử lại sau."),
                ChatFailure.QuotaExceeded => ApiProblem.Create(StatusCodes.Status429TooManyRequests,
                    "CHAT_QUOTA_EXCEEDED", "Trợ lý tư vấn đang quá tải, vui lòng thử lại sau ít phút."),
                ChatFailure.Timeout => ApiProblem.Create(StatusCodes.Status504GatewayTimeout,
                    "CHAT_TIMEOUT", "Trợ lý phản hồi quá lâu, vui lòng thử lại."),
                ChatFailure.Network => ApiProblem.Create(StatusCodes.Status502BadGateway,
                    "CHAT_NETWORK_ERROR", "Không kết nối được dịch vụ trợ lý, vui lòng thử lại."),
                ChatFailure.EmptyReply => ApiProblem.Create(StatusCodes.Status502BadGateway,
                    "CHAT_EMPTY_REPLY", "Trợ lý không trả lời được câu này, bạn thử hỏi cách khác nhé."),
                _ => ApiProblem.Create(StatusCodes.Status502BadGateway,
                    "CHAT_UPSTREAM_ERROR", "Dịch vụ trợ lý đang lỗi, vui lòng thử lại sau.")
            };
        }
    }
}
