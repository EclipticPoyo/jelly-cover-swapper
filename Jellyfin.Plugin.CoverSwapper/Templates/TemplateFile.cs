namespace Jellyfin.Plugin.CoverSwapper.Templates;

public record TemplateFile(TemplateSpec Spec, byte[] Below, byte[] Above);

/// <summary>A problem with an uploaded template; the message is shown to the user.</summary>
public class TemplateException : Exception
{
    public TemplateException(string message)
        : base(message)
    {
    }
}
