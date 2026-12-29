using System; using System.IO; using UnityEngine;
/// Preview of the settlers on grass, enlarged: a row per age, men on the left, women on the right.
///   tools/preview.sh program SettlerPic tools/SettlerPic.cs /tmp/pv/settlers.ppm
public static class SettlerPic { public static void Main(string[] a) {
  int z = 4, w = SettlerArt.Width, h = 54, W = w * z * 8, H = h * z * 4; var b = new byte[W * H * 3];
  for (int i = 0; i < W * H; i++) { b[i * 3] = 102; b[i * 3 + 1] = 163; b[i * 3 + 2] = 71; }
  for (int s = 0; s < 4; s++) for (int k = 0; k < 8; k++) { var px = SettlerArt.Paint(k < 4 ? Gender.Male : Gender.Female, (LifeStage)s, k % 4);
    for (int y = 0; y < h * z; y++) for (int x = 0; x < w * z; x++) { var c = px[y / z * w + x / z]; int o = ((s * h * z + h * z - 1 - y) * W + k * w * z + x) * 3; float al = c.a / 255f;
      b[o] = (byte)(b[o] * (1 - al) + c.r * al); b[o + 1] = (byte)(b[o + 1] * (1 - al) + c.g * al); b[o + 2] = (byte)(b[o + 2] * (1 - al) + c.b * al); } }
  using (var f = File.Create(a[0])) { var hd = System.Text.Encoding.ASCII.GetBytes("P6\n" + W + " " + H + "\n255\n"); f.Write(hd, 0, hd.Length); f.Write(b, 0, b.Length); }
}}
