using System; using System.IO; using System.Collections.Generic; using UnityEngine; using UnityEngine.Tilemaps;
// Draws a generated world as WorldRenderer would: dual-grid ground, then the
// standing objects (ResourceMarkers' tilemaps), buildings and a few people,
// sorted by how far up the screen their foot is (Unity's custom axis 0,1,0).
public static class Scene2 {
  struct Item { public float sortY; public Action draw; }
  static float[] img; static int W, H; static float ox, oy; const int PPU = 64;
  static void Blit(Color32[] px, int pw, int ph, float pivotX, float pivotY, float wx, float wy, Color tint, bool mirror) {
    // world → image pixels; y up in world, down in image
    float cx = (wx - ox) * PPU, cy = (wy - oy) * PPU;
    for (int y = 0; y < ph; y++) for (int x = 0; x < pw; x++) {
      var c = px[y * pw + (mirror ? pw - 1 - x : x)]; if (c.a == 0) continue;
      int ix = (int)Math.Floor(cx + x - pivotX * pw), iy = H - 1 - (int)Math.Floor(cy + y - pivotY * ph);
      if (ix < 0 || iy < 0 || ix >= W || iy >= H) continue;
      int o = (iy * W + ix) * 3; float al = c.a / 255f;
      img[o]   = img[o]  *(1-al) + c.r/255f*tint.r*al; img[o+1] = img[o+1]*(1-al) + c.g/255f*tint.g*al; img[o+2] = img[o+2]*(1-al) + c.b/255f*tint.b*al;
    }
  }
  static Color32[] SpritePixels(Sprite s) {
    int w = (int)s.rect.width, h = (int)s.rect.height; var o = new Color32[w*h];
    for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) o[y*w+x] = s.texture.px[((int)s.rect.y + y) * s.texture.width + (int)s.rect.x + x];
    return o;
  }
  public static void Main(string[] a) {
    int size = 400, view = int.Parse(a[0]); string outPath = a[1]; int seed = int.Parse(a[2]);
    int cxT = int.Parse(a[3]), cyT = int.Parse(a[4]);
    var config = TribeGame.Core.Tests.TestConfig.Default;
    var grid = new WorldGrid(size, size, config);
    var algo = new WorldGenerationAlgorithm(new WorldGenSettings(), new PerlinNoise(seed), seed, null);
    algo.GenerateAll(grid);
    // A road 2 tiles wide through the camp, and a planned (unbuilt) stretch.
    var roadTiles = new List<GridPos>(); var plannedRoad = new List<GridPos>();
    for (int x = cxT - 12; x <= cxT + 12; x++) for (int w = 0; w < 2; w++) { var p = new GridPos(x, cyT + 1 + w); if (x > cxT + 5) plannedRoad.Add(p); else roadTiles.Add(p); }
    for (int y = cyT - 12; y <= cyT; y++) roadTiles.Add(new GridPos(cxT - 6, y));
    foreach (var p in roadTiles) { var t = grid.GetTile(p); t.resources.Clear(); t.road = true; }
    foreach (var p in plannedRoad) { var t = grid.GetTile(p); t.resources.Clear(); }
    var roadArt = RoadTiles.Build();
    var look = new GroundLookSettings();
    var ground = GroundTiles.Build(look.averageTint); var edges = TransitionTiles.Build(ground);
    var comp = new GroundComposer(ground, edges, look); comp.Load(size, size, (x, y) => grid.GetTile(x, y));
    int x0 = cxT - view/2, y0 = cyT - view/2;
    // image covers the view diamond's bounding box
    float sx0, sy0, sx1, sy1, sxl, syl, sxr, syr;
    IsoMath.TileToScreen(x0, y0, out sx0, out sy0); IsoMath.TileToScreen(x0+view, y0+view, out sx1, out sy1);
    IsoMath.TileToScreen(x0, y0+view, out sxl, out syl); IsoMath.TileToScreen(x0+view, y0, out sxr, out syr);
    ox = sxl; oy = sy0 - 0.2f; W = (int)((sxr - sxl) * PPU); H = (int)((sy1 - oy + 1.6f) * PPU);
    img = new float[W*H*3]; for (int i = 0; i < img.Length; i += 3) { img[i]=0.08f; img[i+1]=0.1f; img[i+2]=0.06f; }
    // ground (dual grid, half a tile down: cell (i,j) centred on tile point (i,j))
    var pieces = new GroundPiece[4];
    for (int i = x0+1; i < x0+view; i++) for (int j = y0+1; j < y0+view; j++) {
      int n = comp.Compose(i, j, pieces); float wx, wy; IsoMath.TileToScreen(i, j, out wx, out wy);
      for (int k = 0; k < n; k++) { var sp = pieces[k].tile.sprite; Blit(SpritePixels(sp), (int)sp.rect.width, (int)sp.rect.height, 0.5f, 0.5f, wx, wy, pieces[k].color, false); }
    }
    // roads on the ground
    foreach (var p in roadTiles) { var sp = roadArt[(int)(GroundLook.Hash01(p.x, p.y, 4049) * 16) & 15].sprite; float wx, wy; IsoMath.TileCentre(p.x, p.y, out wx, out wy);
      Blit(SpritePixels(sp), 64, 32, 0.5f, 0.5f, wx, wy, Color.white, false); }
    var blank = new Color32[64*32]; for (int y=0;y<32;y++) for (int x=0;x<64;x++) blank[y*64+x] = GroundTiles.InDiamond(x,y) ? new Color32(255,255,255,255) : new Color32(0,0,0,0);
    var rim = new Color32[64*32]; for (int y=0;y<32;y++) for (int x=0;x<64;x++) { bool i = GroundTiles.InDiamond(x,y); bool r = i && (!GroundTiles.InDiamond(x-3,y) || !GroundTiles.InDiamond(x+3,y)); rim[y*64+x] = !i ? new Color32(0,0,0,0) : r ? new Color32(255,255,255,255) : new Color32(255,255,255,150); }
    var siteCol = new Color(0.70f,0.68f,0.64f,1f);
    foreach (var p in plannedRoad) { float wx, wy; IsoMath.TileCentre(p.x, p.y, out wx, out wy); var hb = new Color32[blank.Length]; for (int k=0;k<hb.Length;k++) hb[k]=new Color32(255,255,255,(byte)(blank[k].a/2)); Blit(hb, 64, 32, 0.5f, 0.5f, wx, wy, siteCol, false); }
    // zones (ZoneTool overlay): housing zone, a storage zone, a forbid zone
    Action<int,int,int,int,Color> zone = (zx, zy, zw, zh, c) => { for (int i = zx; i < zx+zw; i++) for (int j = zy; j < zy+zh; j++) { float wx, wy; IsoMath.TileCentre(i, j, out wx, out wy);
        var px = new Color32[64*32]; for (int k = 0; k < px.Length; k++) { var q = rim[k]; px[k] = new Color32(q.r, q.g, q.b, (byte)(q.a * c.a)); }
        Blit(px, 64, 32, 0.5f, 0.5f, wx, wy, c, false); } };
    zone(cxT + 6, cyT - 6, 6, 5, new Color(0.98f,0.76f,0.30f,0.30f));
    zone(cxT - 12, cyT + 4, 5, 5, new Color(0.40f,0.62f,0.98f,0.30f));
    zone(cxT + 6, cyT + 4, 4, 4, new Color(0.95f,0.15f,0.10f,0.32f));
    var items = new List<Item>();
    // objects
    var gridT = new GameObject("Grid").transform;
    var markers = new ResourceMarkers(gridT, 5, 1f);
    markers.Reset(size, size);
    markers.Refresh((x, y) => grid.GetTile(x, y), size, size, new RectInt(x0+1, y0+1, view-1, view-1));
    foreach (var go in GameObjectsUnder(gridT, markers)) {
      foreach (var d in go.cells.Values) {
        var t = (Tile)d.tile; var sp = t.sprite; var pix = SpritePixels(sp);
        float wx, wy; IsoMath.TileCentre(d.position.x, d.position.y, out wx, out wy);
        float sortY = wy; var dd = d;
        items.Add(new Item { sortY = sortY, draw = () => Blit(pix, (int)sp.rect.width, (int)sp.rect.height, (float)ObjectArt.FootX/ObjectArt.Width, (float)ObjectArt.FootY/ObjectArt.Height, wx + dd.transform.m03, wy + dd.transform.m13, dd.color, dd.transform.m00 < 0) });
      }
    }
    // buildings (as WorldRenderer: pivot at footprint bottom corner)
    var builds = new (BuildingType t, int w, int h, bool b, Color c, int dx, int dy)[] {
      (BuildingType.CampFire,1,1,true,new Color(1f,0.45f,0.1f), 0, 0),
      (BuildingType.Hut,2,3,true,new Color(0.72f,0.55f,0.38f), 3, -1), (BuildingType.Hut,2,3,true,new Color(0.72f,0.55f,0.38f), -3, 2),
      (BuildingType.Hut,2,3,false,new Color(0.72f,0.55f,0.38f), 3, 4),
      (BuildingType.FoodStockpile,3,3,true,new Color(0.75f,0.30f,0.45f), -4, -4), (BuildingType.Woodpile,3,3,true,new Color(0.5f,0.32f,0.15f), 0, -5),
      (BuildingType.Butchery,2,2,true,new Color(0.60f,0.15f,0.15f), -1, 5) };
    foreach (var b in builds) {
      var pic = BuildingArt.Paint(b.t, b.w, b.h, b.b, b.c);
      int bx = cxT + b.dx, by = cyT + b.dy; float wx, wy; IsoMath.TileToScreen(bx, by, out wx, out wy);
      // clear objects on the footprint (the planner clears sites)
      items.RemoveAll(it => false);
      var p = pic; items.Add(new Item { sortY = wy, draw = () => Blit(p.pixels, p.width, p.height, p.pivot.x, p.pivot.y, wx, wy, Color.white, false) });
    }
    // people: circles of 0.5 tile standing on their feet (CharacterVisuals: pivot 0.08 up)
    var circle = new Color32[32*32]; for (int y=0;y<32;y++) for (int x=0;x<32;x++){ float dx=x+0.5f-16, dy=y+0.5f-16; circle[y*32+x] = dx*dx+dy*dy<=15.5f*15.5f ? new Color32(255,255,255,255) : new Color32(0,0,0,0); }
    var rnd = new System.Random(3);
    for (int k = 0; k < 10; k++) {
      float tx = cxT + (float)rnd.NextDouble()*8-4, ty = cyT + (float)rnd.NextDouble()*8-4; float wx, wy; IsoMath.TileToScreen(tx, ty, out wx, out wy);
      var col = k % 2 == 0 ? new Color(0.6f,0.75f,1f) : new Color(1f,0.7f,0.65f);
      items.Add(new Item { sortY = wy, draw = () => BlitScaled(circle, 32, 0.5f, 0.08f, wx, wy, col, 0.5f) });
    }
    items.Sort((p, q) => q.sortY.CompareTo(p.sortY));   // higher up the screen first
    foreach (var it in items) it.draw();
    var bytes = new byte[img.Length]; for (int i = 0; i < img.Length; i++) bytes[i] = (byte)Math.Max(0, Math.Min(255, img[i]*255));
    using (var f = File.Create(outPath)) { var h = System.Text.Encoding.ASCII.GetBytes("P6\n" + W + " " + H + "\n255\n"); f.Write(h,0,h.Length); f.Write(bytes,0,bytes.Length); }
  }
  static void BlitScaled(Color32[] px, int n, float pivX, float pivY, float wx, float wy, Color tint, float sizeUnits) {
    int s = (int)(sizeUnits * PPU); var o = new Color32[s*s];
    for (int y=0;y<s;y++) for (int x=0;x<s;x++) o[y*s+x] = px[(y*n/s)*n + x*n/s];
    // dark outline for readability
    Blit(o, s, s, pivX, pivY, wx, wy, tint, false);
  }
  static IEnumerable<Tilemap> GameObjectsUnder(Transform t, ResourceMarkers m) {
    var f = typeof(ResourceMarkers).GetField("_layers", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
    foreach (var l in (Array)f.GetValue(m)) yield return (Tilemap)l.GetType().GetField("map").GetValue(l);
  }
}
