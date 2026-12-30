using System.Windows;
using System.Windows.Media;
using QRCoder;

namespace ScanDrop;

internal static class QrImage
{
    /// <summary>Karekodu her boyutta keskin duran çizim olarak üretir. Kamera için hep beyaz üstüne siyahtır.</summary>
    public static DrawingImage Create(string text)
    {
        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(text, QRCodeGenerator.ECCLevel.M);
        var rows = data.ModuleMatrix; // Çevresindeki 4 karelik boşluk dahil
        var cells = new GeometryGroup { FillRule = FillRule.Nonzero };
        for (var y = 0; y < rows.Count; y++)
        for (var x = 0; x < rows.Count; x++)
        {
            if (!rows[y][x]) continue;
            var start = x;
            while (x + 1 < rows.Count && rows[y][x + 1]) x++;
            cells.Children.Add(new RectangleGeometry(new Rect(start, y, x - start + 1, 1)));
        }

        var drawing = new DrawingGroup();
        drawing.Children.Add(new GeometryDrawing(Brushes.White, null, new RectangleGeometry(new Rect(0, 0, rows.Count, rows.Count))));
        drawing.Children.Add(new GeometryDrawing(Brushes.Black, null, cells));
        var image = new DrawingImage(drawing);
        image.Freeze();
        return image;
    }
}
