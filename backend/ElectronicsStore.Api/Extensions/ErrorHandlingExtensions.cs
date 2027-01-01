using ElectronicsStore.Api.Common;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace ElectronicsStore.Api.Extensions;

/// <summary>Bảo đảm mọi lỗi, kể cả lỗi không ai bắt và sai đường dẫn, đều trả application/problem+json có code và message.</summary>
public static class ErrorHandlingExtensions
{
    public static IServiceCollection AddApiErrorHandling(this IServiceCollection services) =>
        // Áp dụng cho lỗi do ASP.NET Core tự tạo trong controller, ví dụ 415 khi gửi sai Content-Type
        services.AddProblemDetails(options => options.CustomizeProblemDetails = context =>
        {
            var problem = context.ProblemDetails;
            if (problem.Extensions.ContainsKey("code"))
            {
                return;
            }

            var (code, message) = Describe(problem.Status ?? context.HttpContext.Response.StatusCode);
            problem.Extensions["code"] = code;
            problem.Extensions["message"] = message;
            problem.Detail = message;
        });

    public static WebApplication UseApiErrorHandling(this WebApplication app)
    {
        // Lỗi không ai bắt: chi tiết chỉ ghi vào log của server, không gửi cho người dùng.
        // Người dùng tự ngắt kết nối giữa chừng thì ASP.NET Core bỏ qua, không tính là lỗi 500.
        app.UseExceptionHandler(errorApp => errorApp.Run(context =>
        {
            var exception = context.Features.Get<IExceptionHandlerFeature>()?.Error;
            // Request hỏng hoặc quá lớn là lỗi phía người gửi (400, 413), không phải lỗi server
            var status = exception is BadHttpRequestException bad ? bad.StatusCode : StatusCodes.Status500InternalServerError;
            return WriteAsync(context, status);
        }));

        // Lỗi không có nội dung: sai đường dẫn (404), sai phương thức (405)...
        app.UseStatusCodePages(context =>
            WriteAsync(context.HttpContext, context.HttpContext.Response.StatusCode));
        return app;
    }

    private static Task WriteAsync(HttpContext context, int status)
    {
        var (code, message) = Describe(status);
        var problem = (ProblemDetails)ApiProblem.Create(status, code, message).Value!;
        context.Response.StatusCode = status;
        return context.Response.WriteAsJsonAsync(problem, (System.Text.Json.JsonSerializerOptions?)null,
            "application/problem+json", context.RequestAborted);
    }

    private static (string Code, string Message) Describe(int status) => status switch
    {
        StatusCodes.Status400BadRequest => ("BAD_REQUEST", "Dữ liệu gửi lên không hợp lệ."),
        StatusCodes.Status401Unauthorized => ("AUTH_REQUIRED", "Bạn cần đăng nhập để tiếp tục."),
        StatusCodes.Status403Forbidden => ("FORBIDDEN", "Tài khoản của bạn không có quyền thực hiện thao tác này."),
        StatusCodes.Status404NotFound => ("NOT_FOUND", "Không tìm thấy nội dung bạn yêu cầu."),
        StatusCodes.Status405MethodNotAllowed => ("METHOD_NOT_ALLOWED", "Đường dẫn này không hỗ trợ thao tác vừa gửi."),
        StatusCodes.Status413PayloadTooLarge => ("PAYLOAD_TOO_LARGE", "Dữ liệu gửi lên quá lớn."),
        StatusCodes.Status415UnsupportedMediaType => ("UNSUPPORTED_MEDIA_TYPE", "Định dạng dữ liệu gửi lên không được hỗ trợ."),
        >= 500 => ("INTERNAL_ERROR", "Máy chủ đang gặp sự cố. Vui lòng thử lại sau."),
        _ => ("REQUEST_FAILED", "Không xử lý được yêu cầu. Vui lòng thử lại.")
    };
}
