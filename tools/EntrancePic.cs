using System; using System.IO; using UnityEngine;
/// Preview of the dungeon entrances: a row per variant, a column per kind, on grass.
public static class EntrancePic { public static void Main(string[] a) {
  int w = EntranceArt.Width, h = EntranceArt.Height, kinds = 8, rows = EntranceArt.Variants, W = w * kinds, H = h * rows;
  var b = new byte[W * H * 3];
  for (int i = 0; i < W * H; i++) { b[i * 3] = 102; b[i * 3 + 1] = 163; b[i * 3 + 2] = 71; }
  for (int k = 0; k < kinds; k++) for (int v = 0; v < rows; v++) { var px = EntranceArt.Paint((EntranceType)k, v);
    for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) { var c = px[y * w + x]; int o = ((v * h + h - 1 - y) * W + k * w + x) * 3; float al = c.a / 255f;
      b[o] = (byte)(b[o] * (1 - al) + c.r * al); b[o + 1] = (byte)(b[o + 1] * (1 - al) + c.g * al); b[o + 2] = (byte)(b[o + 2] * (1 - al) + c.b * al); } }
  using (var f = File.Create(a[0])) { var hd = System.Text.Encoding.ASCII.GetBytes("P6\n" + W + " " + H + "\n255\n"); f.Write(hd, 0, hd.Length); f.Write(b, 0, b.Length); }
}}
