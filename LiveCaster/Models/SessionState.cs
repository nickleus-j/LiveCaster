namespace LiveCaster.Models;

public record SessionState(
    string Code,
    string StageName,
    bool Live,
    bool Audio,
    bool Video,
    string Caption,
    string Watermark,
    string WmPos
);
public sealed record LocalizationMatch(string Key, string Value, double Score);