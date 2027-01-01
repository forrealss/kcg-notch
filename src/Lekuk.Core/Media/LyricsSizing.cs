namespace Lekuk.Core.Media;

/// <summary>Ukuran lirik di layar penuh. Satuannya sudah dibagi skala tampilan.</summary>
public static class LyricsSizing
{
    private const double UsualWidth = 960, UsualHeight = 540, MostOfScreen = 0.7;

    /// <summary>Pengali ukuran huruf supaya tampak sebanding di layar sebesar ini.</summary>
    public static double Growth(double width, double height) => Math.Max(1, Math.Min(width / UsualWidth, height / UsualHeight));

    /// <summary>Pengecil bila semua barisnya lebih tinggi daripada ruangnya; 1 berarti sudah muat.</summary>
    public static double Shrink(double span, double height) => span <= 0 ? 1 : Math.Min(1, height * MostOfScreen / span);
}
