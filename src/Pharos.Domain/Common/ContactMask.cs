using System.Text.RegularExpressions;

namespace Pharos.Domain.Common;

/// <summary>Takes emails and phone numbers out of a text before it goes to a speech or voice provider.</summary>
public static partial class ContactMask
{
    public static string Hide(string text, bool english = false) =>
        PhoneRegex().Replace(
            EmailRegex().Replace(text, english ? "the email on your screen" : "الإيميل اللي قدامك"),
            english ? "the number on your screen" : "الرقم اللي قدامك");

    [GeneratedRegex(@"[\w.+-]+@[\w-]+(\.[\w-]+)+")]
    private static partial Regex EmailRegex();

    [GeneratedRegex(@"(?<!\d)(?!\d{4}-\d{2}-\d{2}(?!\d))\+?\d(?:[ \-]?\d){7,14}(?!\d)")]
    private static partial Regex PhoneRegex();
}
