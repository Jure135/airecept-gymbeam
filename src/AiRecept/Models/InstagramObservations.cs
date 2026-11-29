namespace AiRecept.Models;

/// <summary>
/// Manually collected Instagram evidence (Instagram blocks automated reading of posts without login).
/// A human opens the public profile, records post links, captions and visible metrics. Optional input.
/// </summary>
public sealed class InstagramObservations
{
    public string CollectedAt { get; set; } = "";
    public string CollectedBy { get; set; } = "";
    public string Method { get; set; } = "";
    public InstagramProfileObservation Profile { get; set; } = new();
    public List<InstagramPostObservation> Posts { get; set; } = new();
    public List<string> GeneralNotes { get; set; } = new();
}

public sealed class InstagramProfileObservation
{
    public string Handle { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public string Followers { get; set; } = "";
    public string Following { get; set; } = "";
    public string Bio { get; set; } = "";
    public string Link { get; set; } = "";
    public List<string> Highlights { get; set; } = new();
    public string ProfilePicture { get; set; } = "";
}

public sealed class InstagramPostObservation
{
    public string Id { get; set; } = "";
    public string Url { get; set; } = "";
    public string Date { get; set; } = "";
    /// <summary>reel | photo | carousel</summary>
    public string Type { get; set; } = "";
    public string Collab { get; set; } = "";
    public string Visual { get; set; } = "";
    public string Caption { get; set; } = "";
    public string Likes { get; set; } = "";
    public string Comments { get; set; } = "";
    public string Notes { get; set; } = "";
}
