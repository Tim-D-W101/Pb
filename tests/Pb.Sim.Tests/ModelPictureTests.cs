using Xunit;

namespace Pb.Sim.Tests;

/// <summary>
/// The pictures that come out of the models (game/art/models) are kept compressed for the graphics card, with their
/// smaller copies, as the walls' are: kept whole, each 2048 × 2048 one took 21 MB of a phone's memory
/// (tools/art/texture-memory.py adds them up).
/// </summary>
public class ModelPictureTests
{
    /// <summary>
    /// A model imported anew comes with its pictures kept whole: in their .import files set compress/mode to 2,
    /// compress/normal_map to 1 for a normal map and to 2 for the rest, and import again. (opponent_c's are left as they
    /// were: that model is being replaced. Once it has been, this exception can go.)
    /// </summary>
    [Fact]
    public void Every_models_pictures_are_compressed_for_the_graphics_card()
    {
        string models = Path.Combine(Path.GetDirectoryName(TestData.Source.Root)!, "art", "models");
        string[] settings = Directory.GetFiles(models, "*.import").Where(f => f.EndsWith(".jpg.import") || f.EndsWith(".png.import")).ToArray();
        Assert.NotEmpty(settings);
        foreach (string file in settings.Where(f => !Path.GetFileName(f).StartsWith("opponent_c_", StringComparison.Ordinal)))
        {
            string name = Path.GetFileName(file);
            string[] lines = File.ReadAllLines(file);
            bool normal = name.Contains("normal", StringComparison.OrdinalIgnoreCase);
            Assert.True(lines.Contains("compress/mode=2"), $"{name} is kept whole in the graphics card's memory");
            Assert.True(lines.Contains("mipmaps/generate=true"), $"{name} has no smaller copies");
            Assert.True(lines.Contains($"compress/normal_map={(normal ? 1 : 2)}"), $"{name} is {(normal ? "" : "not ")}a normal map, and its import says otherwise");
        }
    }
}
