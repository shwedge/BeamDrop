using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

namespace BeamDropWindows
{
    /// <summary>
    /// Shared Apple Liquid Glass visual tokens, vector icon geometry, and MTU-safe
    /// drag thumbnail generator keeping Android and Windows consistent 1:1.
    /// </summary>
    public static class CrossPlatformContract
    {
        public const string AppVersionDisplay = "2.5.4";

        // Dark Palette Tokens matching Android Color.kt BeamVisualTheme
        public static readonly System.Windows.Media.Color DarkBackdrop = System.Windows.Media.Color.FromRgb(10, 13, 18);     // #0A0D12
        public static readonly System.Windows.Media.Color DarkSidebar = System.Windows.Media.Color.FromRgb(18, 22, 31);      // #12161F
        public static readonly System.Windows.Media.Color DarkCard = System.Windows.Media.Color.FromRgb(24, 29, 39);         // #181D27
        public static readonly System.Windows.Media.Color DarkPill = System.Windows.Media.Color.FromRgb(34, 41, 56);         // #222938
        public static readonly System.Windows.Media.Color DarkBorder = System.Windows.Media.Color.FromRgb(51, 65, 85);       // #334155
        public static readonly System.Windows.Media.Color DarkTextPrimary = System.Windows.Media.Color.FromRgb(248, 250, 252);
        public static readonly System.Windows.Media.Color DarkTextSecondary = System.Windows.Media.Color.FromRgb(203, 213, 225);

        // Light Palette Tokens matching Android Color.kt BeamVisualTheme
        public static readonly System.Windows.Media.Color LightBackdrop = System.Windows.Media.Color.FromRgb(242, 245, 249); // #F2F5F9
        public static readonly System.Windows.Media.Color LightSidebar = System.Windows.Media.Color.FromRgb(232, 237, 244);  // #E8EDF4
        public static readonly System.Windows.Media.Color LightCard = System.Windows.Media.Colors.White;                      // #FFFFFF
        public static readonly System.Windows.Media.Color LightPill = System.Windows.Media.Color.FromRgb(228, 236, 244);     // #E4ECF4
        public static readonly System.Windows.Media.Color LightBorder = System.Windows.Media.Color.FromRgb(203, 213, 225);   // #CBD5E1
        public static readonly System.Windows.Media.Color LightTextPrimary = System.Windows.Media.Color.FromRgb(15, 23, 42); // #0F172A
        public static readonly System.Windows.Media.Color LightTextSecondary = System.Windows.Media.Color.FromRgb(71, 85, 105);

        // Crisp Material-matched SVG Path geometry strings (24x24 viewbox -> 16px)
        public const string PathRadarReceive = "M12,4A8,8 0 0,0 4,12A8,8 0 0,0 12,20A8,8 0 0,0 20,12A8,8 0 0,0 12,4M12,7A5,5 0 0,1 17,12A5,5 0 0,1 12,17A5,5 0 0,1 7,12A5,5 0 0,1 12,7M12,10A2,2 0 0,0 10,12A2,2 0 0,0 12,14A2,2 0 0,0 14,12A2,2 0 0,0 12,10Z";
        public const string PathSendPaperPlane = "M2,21L23,12L2,3V10L17,12L2,14V21Z";
        public const string PathSettingsGear = "M12,15.5A3.5,3.5 0 0,1 8.5,12A3.5,3.5 0 0,1 12,8.5A3.5,3.5 0 0,1 15.5,12A3.5,3.5 0 0,1 12,15.5M19.43,12.97C19.47,12.65 19.5,12.33 19.5,12C19.5,11.67 19.47,11.34 19.43,11L21.54,9.37C21.73,9.22 21.78,8.95 21.66,8.73L19.66,5.27C19.54,5.05 19.27,4.96 19.05,5.05L16.56,6.05C16.04,5.66 15.5,5.32 14.87,5.07L14.5,2.42C14.46,2.18 14.25,2 14,2H10C9.75,2 9.54,2.18 9.5,2.42L9.13,5.07C8.5,5.32 7.96,5.66 7.44,6.05L4.95,5.05C4.73,4.96 4.46,5.05 4.34,5.27L2.34,8.73C2.21,8.95 2.27,9.22 2.46,9.37L4.57,11C4.53,11.34 4.5,11.67 4.5,12C4.5,12.33 4.53,12.65 4.57,12.97L2.46,14.63C2.27,14.78 2.21,15.05 2.34,15.27L4.34,18.73C4.46,18.95 4.73,19.03 4.95,18.95L7.44,17.94C7.96,18.34 8.5,18.68 9.13,18.93L9.5,21.58C9.54,21.82 9.75,22 10,22H14C14.25,22 14.46,21.82 14.5,21.58L14.87,18.93C15.5,18.67 16.04,18.34 16.56,17.94L19.05,18.95C19.27,19.03 19.54,18.95 19.66,18.73L21.66,15.27C21.78,15.05 21.73,14.78 21.54,14.63L19.43,12.97Z";
        public const string PathHistoryClock = "M13.5,8H12V13L16.28,15.54L17,14.33L13.5,12.25V8M13,3A9,9 0 0,0 4,12H1L4.96,16.03L9,12H6A7,7 0 0,1 13,5A7,7 0 0,1 20,12A7,7 0 0,1 13,19C11.07,19 9.32,18.21 8.06,16.94L6.64,18.36C8.27,20 10.5,21 13,21A9,9 0 0,0 22,12A9,9 0 0,0 13,3Z";

        /// <summary>
        /// Generates a &lt;= 680-byte (&lt;= 84px) JPEG Base64 preview thumbnail for Windows -> Android
        /// DRAG_START telemetry so Android displays the live preview card symmetrically without UDP fragmentation.
        /// </summary>
        public static string GenerateSingleDatagramThumbnailBase64(string filePath)
        {
            if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath)) return "";
            string ext = Path.GetExtension(filePath).ToLowerInvariant();
            if (ext != ".jpg" && ext != ".jpeg" && ext != ".png" && ext != ".bmp") return "";

            try
            {
                using (var src = Image.FromFile(filePath))
                {
                    ImageCodecInfo jpegCodec = FindJpegCodec();
                    if (jpegCodec == null) return "";

                    int[] dims = new int[] { 84, 72, 56, 44 };
                    using (var ms = new MemoryStream())
                    {
                        for (int d = 0; d < dims.Length; d++)
                        {
                            int maxDim = dims[d];
                            double ratio = Math.Min((double)maxDim / Math.Max(1, src.Width), (double)maxDim / Math.Max(1, src.Height));
                            if (ratio > 1.0) ratio = 1.0;
                            int dstW = Math.Max(1, (int)Math.Round(src.Width * ratio));
                            int dstH = Math.Max(1, (int)Math.Round(src.Height * ratio));

                            using (var bmp = new Bitmap(dstW, dstH))
                            using (var g = Graphics.FromImage(bmp))
                            {
                                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                                g.DrawImage(src, 0, 0, dstW, dstH);

                                for (long q = 74L; q >= 28L; q -= 14L)
                                {
                                    ms.SetLength(0);
                                    using (var ep = new EncoderParameters(1))
                                    {
                                        ep.Param[0] = new EncoderParameter(Encoder.Quality, q);
                                        bmp.Save(ms, jpegCodec, ep);
                                    }
                                    if (ms.Length <= 680)
                                    {
                                        return Convert.ToBase64String(ms.ToArray());
                                    }
                                }
                            }
                        }
                    }
                }
            }
            catch { }
            return "";
        }

        private static ImageCodecInfo FindJpegCodec()
        {
            ImageCodecInfo[] codecs = ImageCodecInfo.GetImageEncoders();
            for (int i = 0; i < codecs.Length; i++)
            {
                if (codecs[i].FormatID == ImageFormat.Jpeg.Guid) return codecs[i];
            }
            return null;
        }
    }
}
