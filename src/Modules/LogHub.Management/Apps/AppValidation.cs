using System.Text.RegularExpressions;

namespace LogHub.Management.Apps;

internal static partial class AppValidation
{
    public const int MaxRetentionDays = 365;

    [GeneratedRegex("^[a-z0-9]([a-z0-9-]{1,38})[a-z0-9]$")]
    private static partial Regex SlugRegex();

    [GeneratedRegex("^[a-z0-9-]{2,20}$")]
    private static partial Regex EnvRegex();

    public static Dictionary<string, string[]> ValidateCreate(CreateAppRequest r)
    {
        var errors = new Dictionary<string, string[]>();
        if (string.IsNullOrWhiteSpace(r.Slug) || !SlugRegex().IsMatch(r.Slug))
            errors["slug"] = ["Mã ứng dụng dài 3–40 ký tự, chỉ gồm chữ thường, số và dấu gạch ngang."];
        ValidateCommon(r.Name, r.Description, r.Retention, errors);
        return errors;
    }

    public static Dictionary<string, string[]> ValidateUpdate(UpdateAppRequest r)
    {
        var errors = new Dictionary<string, string[]>();
        ValidateCommon(r.Name, r.Description, r.Retention, errors);
        return errors;
    }

    public static Dictionary<string, string[]> ValidateKey(CreateApiKeyRequest r)
    {
        var errors = new Dictionary<string, string[]>();
        if (string.IsNullOrWhiteSpace(r.Name) || r.Name.Length > 60)
            errors["name"] = ["Tên key bắt buộc, tối đa 60 ký tự."];
        if (string.IsNullOrWhiteSpace(r.Env) || !EnvRegex().IsMatch(r.Env))
            errors["env"] = ["Môi trường dài 2–20 ký tự, chỉ gồm chữ thường, số và dấu gạch ngang (vd: production)."];
        return errors;
    }

    private static void ValidateCommon(string name, string? description, RetentionDto? retention, Dictionary<string, string[]> errors)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Length > 100)
            errors["name"] = ["Tên ứng dụng bắt buộc, tối đa 100 ký tự."];
        if (description is { Length: > 500 })
            errors["description"] = ["Mô tả tối đa 500 ký tự."];
        if (retention is not null)
        {
            if (!InRange(retention.DebugDays) || !InRange(retention.InformationDays) || !InRange(retention.WarningDays))
                errors["retention"] = [$"Số ngày lưu phải từ 1 đến {MaxRetentionDays}."];
        }
    }

    private static bool InRange(int days) => days is >= 1 and <= MaxRetentionDays;
}
