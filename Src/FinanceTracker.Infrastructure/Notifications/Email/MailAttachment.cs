namespace FinanceTracker.Infrastructure.Notifications.Email;

/// <summary>
/// A file sent with an email, e.g. a monthly review's PDF.
/// </summary>
/// <param name="FileName">What the file is called.</param>
/// <param name="ContentType">What it is, e.g. <c>application/pdf</c>.</param>
/// <param name="Content">The file.</param>
public sealed record MailAttachment(string FileName, string ContentType, ReadOnlyMemory<byte> Content);
