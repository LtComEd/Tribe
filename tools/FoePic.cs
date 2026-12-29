using System; using System.IO; using UnityEngine;
/// Preview of the foes: one after the other on grass, 4 times enlarged.
///   EXTRA_ART="$REPO/Assets/Scripts/World/FoeArt.cs" tools/preview.sh program FoePic tools/FoePic.cs /tmp/pv/foes.ppm
public static class FoePic { public static void Main(string[] a) {
  int z = 4, w = FoeArt.Width, h = FoeArt.Height, W = w * z * 4, H = h * z * 2; var b = new byte[W * H * 3];
  for (int i = 0; i < W * H; i++) { b[i * 3] = 102; b[i * 3 + 1] = 163; b[i * 3 + 2] = 71; }
  for (int k = 0; k < 8; k++) { var px = FoeArt.Paint((EntranceType)k);
    for (int y = 0; y < h * z; y++) for (int x = 0; x < w * z; x++) { var c = px[y / z * w + x / z]; int o = ((k / 4 * h * z + h * z - 1 - y) * W + k % 4 * w * z + x) * 3; float al = c.a / 255f;
      b[o] = (byte)(b[o] * (1 - al) + c.r * al); b[o + 1] = (byte)(b[o + 1] * (1 - al) + c.g * al); b[o + 2] = (byte)(b[o + 2] * (1 - al) + c.b * al); } }
  using (var f = File.Create(a[0])) { var hd = System.Text.Encoding.ASCII.GetBytes("P6\n" + W + " " + H + "\n255\n"); f.Write(hd, 0, hd.Length); f.Write(b, 0, b.Length); }
}}
