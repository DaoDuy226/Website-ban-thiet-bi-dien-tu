using System.Collections;
using System.ComponentModel.DataAnnotations;

namespace ElectronicsStore.Api.Common;

/// <summary>Danh sách gửi lên không được chứa phần tử null, ví dụ "items": [null]. Danh sách null do [Required] kiểm tra.</summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class NoNullItemsAttribute : ValidationAttribute
{
    public override bool IsValid(object? value) =>
        value is not IEnumerable items || items.Cast<object?>().All(item => item is not null);
}
