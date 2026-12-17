namespace Jellyfin.Plugin.CoverSwapper.Templates;

public class TemplateSpec
{
    public int V { get; set; }

    public int Width { get; set; }

    public int Height { get; set; }

    public TitleSpec Title { get; set; } = new();
}

public class TitleSpec
{
    public string Font { get; set; } = "Anton";

    public int Weight { get; set; } = 400;

    public float Size { get; set; } = 160;

    public float X { get; set; }

    public float Y { get; set; }

    public float Angle { get; set; }

    public string Align { get; set; } = "center";

    public float Spacing { get; set; }

    public bool Upper { get; set; }

    public float Room { get; set; } = 1700;

    public FillSpec Fill { get; set; } = new();

    public OutlineSpec Outline { get; set; } = new();

    public ShadowSpec Shadow { get; set; } = new();

    public GlowSpec Glow { get; set; } = new();
}

public class FillSpec
{
    public string C1 { get; set; } = "#ffffff";

    public string? C2 { get; set; }

    public float Angle { get; set; } = 90;

    public List<StopSpec> Stops { get; set; } = new();
}

public class StopSpec
{
    public float At { get; set; }

    public string Color { get; set; } = "#ffffff";
}

public class OutlineSpec
{
    public float Width { get; set; }

    public string Color { get; set; } = "#000000";
}

public class ShadowSpec
{
    public bool On { get; set; }

    public float Blur { get; set; } = 12;

    public float Dx { get; set; }

    public float Dy { get; set; } = 6;

    public string Color { get; set; } = "#000000";
}

public class GlowSpec
{
    public float Blur { get; set; }

    public string Color { get; set; } = "#7c6cff";
}
