using Microsoft.AspNetCore.Mvc;

namespace ElectronicsStore.Api.Common;

/// <summary>
/// Tạo lỗi theo định dạng application/problem+json, có thêm trường "code" (để React chọn thông báo)
/// và "message" (câu thông báo tiếng Việt, giống "detail").
/// </summary>
public static class ApiProblem
{
    public static ObjectResult Create(int status, string code, string message, IDictionary<string, string[]>? errors = null)
    {
        ProblemDetails problem = errors is null
            ? new ProblemDetails()
            : new ValidationProblemDetails(errors);

        problem.Status = status;
        problem.Title = ReasonPhrase(status);
        problem.Detail = message;
        problem.Extensions["code"] = code;
        problem.Extensions["message"] = message;

        return new ObjectResult(problem)
        {
            StatusCode = status,
            ContentTypes = { "application/problem+json" }
        };
    }

    private static string ReasonPhrase(int status) =>
        Microsoft.AspNetCore.WebUtilities.ReasonPhrases.GetReasonPhrase(status);
}
