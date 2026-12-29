#!/bin/bash
# Does every text on the screen fit? Runs the real panels (Assets/Scripts/UI)
# with a village of <days> days against stand-ins (HudFake.cs), at four window
# sizes, reports each text its place would cut, and draws pictures of the
# panels to /tmp/pv/hud_<panel>_<width>.png. No Unity needed.
#   hudcheck.sh [days]        (default 20; needs python3 with pillow and fonttools)
# The colours and the look of buttons are only roughly Unity's.
REPO=${REPO:-/home/claude/tribe}; T=$(cd "$(dirname "$0")" && pwd); O=/tmp/pv; mkdir -p $O; rm -f $O/hud_*
F=/usr/share/fonts/truetype/liberation/LiberationSans
python3 - $F > $O/widths.txt <<'PY'
import sys
from fontTools.ttLib import TTFont
r,b=[TTFont(sys.argv[1]+s) for s in ('-Regular.ttf','-Bold.ttf')]
for c in range(32,0x3000):
    if c in r.getBestCmap() and c in b.getBestCmap():
        print(c,*[round(f['hmtx'][f.getBestCmap()[c]][0]/f['head'].unitsPerEm,4) for f in (r,b)])
PY
cd "$REPO" && U=Assets/Scripts/UI
rm -f $O/hud.exe
mcs -langversion:7.2 -define:ENABLE_LEGACY_INPUT_MANAGER -nowarn:0067,0219,0414,0649,0169,0162,0108 -out:$O/hud.exe -main:HudCheck -r:System.Runtime.Serialization -r:System.Xml -r:System.Core -r:/usr/lib/cli/nunit.framework-2.6.3/nunit.framework.dll \
  $(find Assets/Scripts/Core -name '*.cs') $(find Tests/TribeGame.Core.Tests/Infrastructure -name '*.cs') "$T/HudFake.cs" "$T/HudCheck.cs" \
  $U/Hud.cs $U/OnScreenUI.cs $U/ZoneTool.cs $U/SpeechView.cs $U/ElderView.cs $U/ExitView.cs $U/DevView.cs $U/FightView.cs $U/EmissaryView.cs $U/DiagnosticsPanel.cs 2>&1 | grep -E "error" | head -30
[ -f $O/hud.exe ] || { echo "BUILD FAILED"; exit 1; }
cp /usr/lib/cli/nunit.framework-2.6.3/nunit.framework.dll $O/; rm -rf $O/Config; cp -r Assets/Resources/Config $O/
(cd $O && mono --debug hud.exe widths.txt ${1:-20})
python3 - $F <<'PY'
import sys,glob
from PIL import Image,ImageDraw,ImageFont
fonts={}
def font(n,b):
    k=(n,b)
    if k not in fonts: fonts[k]=ImageFont.truetype(sys.argv[1]+('-Bold.ttf' if b else '-Regular.ttf'),n)
    return fonts[k]
for f in glob.glob('/tmp/pv/hud_*.tsv'):
    w=int(f.rsplit('_',1)[1][:-4]); h=w*9//16
    im=Image.new('RGB',(w,h),(96,140,72))
    for l in open(f,encoding='utf-8').read().split('\n'):
        if not l: continue
        p=l.split('\t'); x,y,rw,rh,cx,cy,cw,ch=map(float,p[:8]); bg=[float(v) for v in p[8].split(',')]; fg=[float(v) for v in p[9].split(',')]
        n=int(p[10]); al=p[12]; pl,pr,pt,pb=map(int,p[13].split(',')); lh=float(p[14]); lines=p[15].split('\x01')
        x0,y0,x1,y1=[int(v) for v in (max(x,cx),max(y,cy),min(x+rw,cx+cw),min(y+rh,cy+ch))]
        if x1<=x0 or y1<=y0: continue
        part=im.crop((x0,y0,x1,y1)); d=ImageDraw.Draw(part)
        if bg[3]>0: part=Image.blend(part,Image.new('RGB',part.size,tuple(int(255*v) for v in bg[:3])),bg[3]); d=ImageDraw.Draw(part)
        ty=y+pt if al=='UpperLeft' else y+pt+(rh-pt-pb-lh*len(lines))/2
        for t in lines:
            fo=font(n,p[11]=='1'); tx=x+pl if al!='MiddleCenter' else x+pl+(rw-pl-pr-fo.getlength(t))/2
            d.text((tx-x0,ty-y0),t,font=fo,fill=tuple(int(255*v) for v in fg[:3])); ty+=lh
        im.paste(part,(x0,y0))
    im.save(f[:-4]+'.png')
PY
