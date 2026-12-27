using System.ComponentModel.DataAnnotations;

namespace ElectronicsStore.Api.Dtos.Chat;

/// <summary>
/// Câu hỏi gửi tới trợ lý tư vấn. Khớp với widget StoreChat:
/// câu hỏi tối đa 1.000 ký tự, lịch sử tối đa 20 tin nhắn (10 cặp hỏi/đáp).
/// </summary>
public sealed class ChatRequest
{
    public const int MaxMessageLength = 1000;
    public const int MaxHistoryItems = 20;

    [Required(ErrorMessage = "Vui lòng nhập câu hỏi.")]
    [StringLength(MaxMessageLength, ErrorMessage = "Câu hỏi tối đa 1.000 ký tự.")]
    public string Message { get; set; } = string.Empty;

    [MaxLength(MaxHistoryItems, ErrorMessage = "Lịch sử hội thoại tối đa 20 tin nhắn.")]
    public List<ChatHistoryItem> History { get; set; } = [];
}

/// <summary>
/// Một tin nhắn cũ trong phiên chat. role: "user" hoặc "assistant".
/// Tối đa 2.000 ký tự/tin (câu trả lời của bot dưới 200 từ), tránh request quá lớn đốt token Gemini.
/// </summary>
public sealed class ChatHistoryItem
{
    public const int MaxContentLength = 2000;

    [Required(ErrorMessage = "Thiếu role của tin nhắn.")]
    [RegularExpression("^(user|assistant)$", ErrorMessage = "Role chỉ được là \"user\" hoặc \"assistant\".")]
    public string Role { get; set; } = string.Empty;

    [Required(ErrorMessage = "Tin nhắn trong lịch sử không được trống.")]
    [StringLength(MaxContentLength, ErrorMessage = "Một tin nhắn trong lịch sử tối đa 2.000 ký tự.")]
    public string Content { get; set; } = string.Empty;
}

public record ChatResponse(string Reply);
