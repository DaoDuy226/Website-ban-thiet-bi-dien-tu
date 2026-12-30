namespace ElectronicsStore.Api.Services.Chat;

/// <summary>
/// Cấu hình Gemini, mục "Gemini" trong appsettings.
/// ApiKey KHÔNG đặt trong appsettings commit lên git: dùng biến môi trường Gemini__ApiKey
/// hoặc User Secrets "Gemini:ApiKey" (hướng dẫn: docs/chatbox-gemini-setup.md).
/// </summary>
public sealed class GeminiOptions
{
    public const string SectionName = "Gemini";

    public string? ApiKey { get; set; }

    /// <summary>Tên model Gemini, ví dụ "gemini-3.5-flash-lite".</summary>
    public string Model { get; set; } = "gemini-3.5-flash-lite";

    public string BaseUrl { get; set; } = "https://generativelanguage.googleapis.com/v1beta/";

    /// <summary>Thời gian chờ Gemini trả lời. Nhỏ hơn timeout 30 giây của widget để server kịp trả lỗi rõ ràng.</summary>
    public int TimeoutSeconds { get; set; } = 25;

    public int MaxOutputTokens { get; set; } = 1024;

    public double Temperature { get; set; } = 0.6;
}

/// <summary>Giới hạn số câu hỏi, mục "Chat:RateLimit". Bảo vệ hạn mức và chi phí khóa Gemini.</summary>
public sealed class ChatRateLimitOptions
{
    public const string SectionName = "Chat:RateLimit";

    /// <summary>Số câu mỗi địa chỉ IP được hỏi trong một khoảng thời gian.</summary>
    public int PermitLimit { get; set; } = 10;

    /// <summary>Số câu cả website được hỏi trong cùng khoảng thời gian đó.</summary>
    public int GlobalPermitLimit { get; set; } = 60;

    public int WindowSeconds { get; set; } = 60;
}
