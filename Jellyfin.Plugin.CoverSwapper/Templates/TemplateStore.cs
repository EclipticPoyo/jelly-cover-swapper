namespace Jellyfin.Plugin.CoverSwapper.Templates;

public class TemplateStore
{
    private readonly string _dir;

    public TemplateStore(string dataFolder)
    {
        _dir = Path.Combine(dataFolder, "template");
    }

    private string FilePath => Path.Combine(_dir, "template.coverswap");

    public bool Exists => File.Exists(FilePath);

    public void Save(TemplateFile file, Stream originalZip)
    {
        Directory.CreateDirectory(_dir);
        var tmp = FilePath + ".tmp";
        originalZip.Position = 0;
        using (var fs = File.Create(tmp))
        {
            originalZip.CopyTo(fs);
        }

        File.Move(tmp, FilePath, overwrite: true);
    }

    public TemplateFile? Load()
    {
        if (!Exists)
        {
            return null;
        }

        try
        {
            using var fs = File.OpenRead(FilePath);
            return TemplateParser.Parse(fs, (_, _) => true);
        }
        catch (Exception ex) when (ex is TemplateException or IOException)
        {
            return null;
        }
    }

    public void Delete()
    {
        if (Exists)
        {
            File.Delete(FilePath);
        }
    }
}
