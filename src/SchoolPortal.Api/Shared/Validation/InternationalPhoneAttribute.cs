namespace SchoolPortal.Api.Shared.Validation;

/// <summary>One format for every phone number, because it is what people log in with.</summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class InternationalPhoneAttribute() : RegularExpressionAttribute(@"^\+[1-9][0-9]{7,14}$")
{
    public override string FormatErrorMessage(string name) =>
        "Use the international format, such as +2348012345678.";
}
