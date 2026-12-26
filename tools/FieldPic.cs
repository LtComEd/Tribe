using System; using System.IO; using UnityEngine;
public static class FieldPic { public static void Main(string[] a) {
  int stages = 5, fw = 3;
  int tileW = 64, tileH = 32;
  int fieldPxW = fw * tileW, fieldPxH = fw * tileH + 12;
  int gap = 24, W = stages * (fieldPxW + gap) + gap, H = fieldPxH + 2 * gap + 4 * 40;
  var img = new float[W * H * 3];
  for (int i = 0; i < W * H; i++) { img[i*3] = 0.36f; img[i*3+1] = 0.55f; img[i*3+2] = 0.27f; }   // grass
  Action<Color32[], int, int, int, int> blit = (px, w, h, ox, oy) => {   // oy: top of picture in image rows (y down)
    for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) { var c = px[y * w + x]; if (c.a == 0) continue;
      int ix = ox + x, iy = oy + (h - 1 - y); if (ix < 0 || iy < 0 || ix >= W || iy >= H) continue; float al = c.a / 255f; int o = (iy * W + ix) * 3;
      img[o] = img[o]*(1-al) + c.r/255f*al; img[o+1] = img[o+1]*(1-al) + c.g/255f*al; img[o+2] = img[o+2]*(1-al) + c.b/255f*al; } };
  for (int s = 0; s < stages; s++) {
    int baseX = gap + s * (fieldPxW + gap) + fieldPxW / 2 - tileW / 2, baseY = gap;
    // back tiles first: higher gx+gy is further back (higher on screen)
    for (int sum = 2 * (fw - 1); sum >= 0; sum--)
      for (int gx = 0; gx < fw; gx++) { int gy = sum - gx; if (gy < 0 || gy >= fw) continue;
        int sx = (gx - gy) * tileW / 2, sy = (2 * (fw - 1) - gx - gy) * tileH / 2;
        int variant = (gx * 3 + gy * 5) & 3;
        blit(FieldTiles.Paint((FieldStage)s, variant), tileW, tileH, baseX + sx, baseY + sy + 6); }
    // the 4 variants of this stage, below, enlarged 2x
    for (int v = 0; v < 4; v++) {
      var p = FieldTiles.Paint((FieldStage)s, v); var big = new Color32[tileW * 2 * tileH * 2];
      for (int y = 0; y < tileH * 2; y++) for (int x = 0; x < tileW * 2; x++) big[y * tileW * 2 + x] = p[(y / 2) * tileW + x / 2];
      if (v < 2) blit(big, tileW * 2, tileH * 2, gap + s * (fieldPxW + gap) + v * (tileW + 2) - 32, fieldPxH + 2 * gap + 0);
      else blit(big, tileW * 2, tileH * 2, gap + s * (fieldPxW + gap) + (v - 2) * (tileW + 2) - 32, fieldPxH + 2 * gap + 70);
    }
  }
  using (var f = File.Create(a[0])) { var hd = System.Text.Encoding.ASCII.GetBytes("P6\n" + W + " " + H + "\n255\n"); f.Write(hd, 0, hd.Length);
    var b = new byte[W * H * 3]; for (int i = 0; i < b.Length; i++) b[i] = (byte)Math.Max(0, Math.Min(255, (int)(img[i] * 255))); f.Write(b, 0, b.Length); }
}}
