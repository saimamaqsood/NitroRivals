using System.Drawing.Drawing2D;
using NitroRivals.Models;

namespace NitroRivals.Forms;

internal static class VehicleArtwork
{
    private static readonly Lazy<Bitmap> RearAtlas = new(() => Load("RaceVehicleRears"));
    private static readonly Rectangle[] RearFrames =
    {
        Rectangle.FromLTRB(192, 14, 575, 318),    // Street Spark
        Rectangle.FromLTRB(940, 33, 1370, 318),  // Turbo Falcon
        Rectangle.FromLTRB(166, 360, 605, 649),  // Vortex GT
        Rectangle.FromLTRB(909, 354, 1395, 650), // Iron Viper
        Rectangle.FromLTRB(168, 674, 602, 1006), // Rally Titan
        Rectangle.FromLTRB(906, 713, 1404, 1002) // Apex RS
    };

    public static int Count => RearFrames.Length;

    public static int Find(Vehicle car) => car.ModelName switch
    {
        "Street Spark" => 0, "Turbo Falcon" => 1, "Vortex GT" => 2,
        "Iron Viper" => 3, "Rally Titan" => 4, "Apex RS" => 5,
        _ => car.VehicleClass switch { "Muscle" => 3, "Truck" => 4, _ => 0 }
    };

    public static Bitmap Load(string name)
    {
        using var stream = typeof(VehicleArtwork).Assembly.GetManifestResourceStream($"NitroRivals.{name}.png")
            ?? throw new InvalidOperationException($"Missing vehicle artwork: {name}");
        using var image = Image.FromStream(stream);
        return new Bitmap(image);
    }

    public static void DrawFront(Graphics graphics, Bitmap artwork, Rectangle frame, Vehicle car)
    {
        int tile = Find(car);
        int cellWidth = artwork.Width / 2;
        int top = artwork.Height * (tile / 2) / 3;
        int bottom = artwork.Height * (tile / 2 + 1) / 3;
        var source = new Rectangle((tile % 2) * cellWidth, top, cellWidth, bottom - top);
        float scale = Math.Min((float)frame.Width / source.Width, (float)frame.Height / source.Height);
        int w = (int)(source.Width * scale), h = (int)(source.Height * scale);
        var destination = new Rectangle(frame.X + (frame.Width - w) / 2, frame.Y + (frame.Height - h) / 2, w, h);
        graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
        graphics.DrawImage(artwork, destination, source, GraphicsUnit.Pixel);
    }

    public static void DrawRear(Graphics graphics, int tile, PointF ground, float width)
    {
        if (width < 1) return;
        Bitmap atlas = RearAtlas.Value;
        Rectangle source = RearFrames[tile];
        float height = width * source.Height / source.Width;
        var destination = new RectangleF(ground.X - width / 2, ground.Y - height, width, height);
        var interpolation = graphics.InterpolationMode;
        graphics.InterpolationMode = InterpolationMode.HighQualityBilinear;
        graphics.DrawImage(atlas, destination, source, GraphicsUnit.Pixel);
        graphics.InterpolationMode = interpolation;
    }
}
