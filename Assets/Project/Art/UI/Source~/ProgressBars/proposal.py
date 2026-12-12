"""Execute python proposal.py com Pillow. Saída apenas em Source~/ProgressBars."""
from pathlib import Path
from functools import lru_cache
import ast
from PIL import Image, ImageDraw, ImageFont

ROOT = Path(__file__).resolve().parent
UI = ROOT.parents[1]
OUT = ROOT / "proposal"
OUT.mkdir(exist_ok=True)
tree = ast.parse((ROOT.parent / "SkillTreeIcons/pixelize.py").read_text("utf-8-sig"))
ramps = next(ast.literal_eval(n.value) for n in tree.body if isinstance(n, ast.Assign)
             and getattr(n.targets[0], "id", "") == "RAMPS")
P = {k: tuple("#"+c for c in colors) for k, colors in ramps.items()}
ink, bark, paper, muted = "#1f0801", "#542a16", "#fff1d2", "#815333"
N = Image.Resampling.NEAREST

def sprite(name):
    return Image.open(UI / "Sprites" / (name+".png")).convert("RGBA")

def zoom(im, n):
    return im.resize((im.width*n, im.height*n), N)

def sliced(src, w, h, b):
    out = Image.new("RGBA", (w,h))
    xs, ys = [0,b,src.width-b,src.width], [0,b,src.height-b,src.height]
    xx, yy = [0,b,w-b,w], [0,b,h-b,h]
    for i in range(3):
        for j in range(3):
            part = src.crop((xs[i],ys[j],xs[i+1],ys[j+1]))
            out.paste(part.resize((xx[i+1]-xx[i],yy[j+1]-yy[j]),N),(xx[i],yy[j]))
    return out

def box(d,x,y,r,b,c,cut=1):
    for j in range(y,b+1):
        pad = max(0,cut-min(j-y,b-j))
        d.line((x+pad,j,r-pad,j),c)

def layers(style,w,color,ratio,thin=False):
    h = 5 if thin else 16
    back = Image.new("RGBA",(w,h))
    fill = Image.new("RGBA",(w,h))
    d = ImageDraw.Draw(back)
    a = style == "A"
    lo,mid,hi = P[color]
    if thin:
        box(d,0,0,w-1,4,ink,int(a))
        left,top = 1,1
    elif a:
        box(d,0,1,w-1,14,ink,3)
        box(d,1,2,w-2,13,P["wood"][0],2)
        box(d,1,2,w-2,11,P["wood"][1],2)
        d.line((3,2,w-4,2),P["wood"][2])
        for x in range(5,w-5,9):
            d.line((x,12,x+2,12),P["wood"][2])
            d.point((x+2,2),P["wood"][0])
        box(d,2,3,w-3,12,ink,2)
        left,top = 3,4
        # Duas folhas no canto da moldura, fora do enchimento.
        for y,row in enumerate(("...ooo",".ooglo","oglloo","olgoo.","ogo...","oo....")):
            for x,k in enumerate(row):
                if k!=".":
                    d.point((x,y),dict(o=ink,g=P["green"][0],l=P["lime"][1])[k])
    else:
        box(d,0,1,w-1,14,ink,1)
        d.rectangle((1,2,w-2,13),P["dark"][2])
        d.line((2,2,w-3,2),P["copper"][1])
        d.rectangle((1,3,w-2,12),ink)
        for x in (1,w-3):
            d.rectangle((x,2,x+1,13),P["copper"][0])
            d.rectangle((x,2,x+1,11),P["copper"][1])
            d.line((x,2,x+1,2),P["copper"][2])
            for y in (4,10):
                d.point((x,y),P["cream"][2])
                d.point((x+1,y+1),P["dark"][1])
        left,top = 4,4
    span = w-2*left
    bottom = h-top-1
    count = max(2,round(span/(6 if not thin or w>16 else 4)))
    seams = set() if a else {round(i*span/count) for i in range(1,count)}
    end = round(span*ratio)
    f = ImageDraw.Draw(fill)
    for i in range(span):
        if i in seams:
            continue
        x = left+i
        bevel = int(a and not thin and i in (0,span-1))
        y,b = top+bevel,bottom-bevel
        d.line((x,y,x,b), "#66402a" if not a else "#59351f")
        d.point((x,y),P["dark"][1])
        if i >= end:
            continue
        f.line((x,y,x,b),mid)
        f.point((x,y),hi)
        f.point((x,b),lo)
        if not thin:
            f.point((x,b-1),lo)
            if not a and (i-1 in seams or i==0):
                f.line((x,y+1,x,y+3),hi)
            if a and i==end-1:
                f.line((x,y+1,x,b-2),hi)
            if a and i%15 in (2,3):
                f.point((x,y+1),hi)
    return back,fill

def bar(*args):
    return Image.alpha_composite(*layers(*args))

@lru_cache(None)
def font(size,bold):
    face = "Bold" if bold else "Regular"
    return ImageFont.truetype(str(UI/"Fontes"/"PixelifySans-PTBR"/f"PixelifySans-{face}.ttf"),size)

def label(im,x,y,string,size=23,color=ink,bold=False,anchor="lm"):
    d = ImageDraw.Draw(im)
    d.fontmode = "1"
    d.text((x,y),string,font=font(size,bold),fill=color,anchor=anchor)

def center(im,x,y,obj):
    im.alpha_composite(obj,(x-obj.width//2,y-obj.height//2))

atlas = Image.open(UI.parent/"Terrain/TerrainAtlas.png").convert("RGBA")
def scene(style):
    im = Image.new("RGBA",(160,36),bark)
    for i,t in enumerate((60,60,60)):
        im.alpha_composite(atlas.crop((0,t*64+12,64,t*64+48)),(64*i,0))
    for x,w,col,p in [(38,48,"gold",.66),(99,16,"teal",.5),(135,14,"red",.33)]:
        center(im,x,18,bar(style,w,col,p,w==14))
    return zoom(im,4)

def button(style,p):
    im = zoom(sliced(sprite("buttons/button_normal"),184,21,7),2)
    center(im,27,21,zoom(sprite("icons/egg").resize((14,14),N),2))
    label(im,50,17,"BERÇÁRIO",17,ink,True)
    # A faixa de 5 px mantém a altura ímpar do HUD. Cada coluna ocupa 2 px.
    track = bar(style,153,"green" if p>=.2 else "fire",p,True)
    im.alpha_composite(track.resize((306,5),N),(50,29))
    return im

def card(style):
    a = style=="A"
    im = zoom(sliced(sprite("panels/panel_plain"),360,682,10),2)
    def txt(x,y,t,n=23,c=ink,b=False):
        label(im,x,y,t,n,c,b)
    def section(y,title):
        ImageDraw.Draw(im).line((40,y-25,679,y-25),"#d4ac76",2)
        txt(40,y,title,23,bark,True)
    txt(40,58,style+"   "+("Trilho de madeira" if a else "Gomos de cobre"),38,bark,True)
    txt(40,102,"A ponta clara indica o avanço contínuo." if a else "Os gomos dão referências para medir o avanço.",23,muted)
    im.alpha_composite(scene(style),(40,134))
    txt(40,301,"Terreno   /   Oficina, orvalho e HP   /   4×",20,muted)
    section(361,"CICLO DE PRODUÇÃO")
    for j,(name,p,col) in enumerate([("Vazio   0%",0,"gold"),("Metade   50%",.5,"gold"),("Pronto   100%",1,"gold"),("Bloqueado",1,"steel")]):
        y = 415+j*69
        txt(40,y,name,24)
        center(im,465,y,zoom(bar(style,64,col,p),4))
    section(699,"LEITURA NO MUNDO")
    txt(279,699,"1×",21,muted,True)
    txt(493,699,"5×",21,muted,True)
    for j,(name,w,col) in enumerate([("Orvalho",16,"teal"),("Cria",48,"pink"),("Oficina",64,"gold"),("HP",14,"green")]):
        y = 761+j*87
        txt(40,y-12,name,24,ink,True)
        txt(40,y+15,f"{w} × {5 if w==14 else 16} px",19,muted)
        for x,n in [(292,1),(512,5)]:
            if w==14:
                for k,(c,p) in enumerate([("green",.92),("gold",.5),("red",.25)]):
                    center(im,x+(k-1)*20*n,y,zoom(bar(style,w,c,p,True),n))
            else:
                center(im,x,y,zoom(bar(style,w,col,.5),n))
    section(1083,"HUD   /   PINCEL EM 2×")
    for j,(t,p) in enumerate([("Área livre   65%",.65),("Alerta   15%",.15)]):
        y = 1133+52*j
        txt(40,y,t)
        center(im,492,y,button(style,p))
    section(1251,"ANIMAÇÃO SUGERIDA")
    txt(40,1290,"Uma faísca acompanha a ponta. Ao completar," if a else "Cada gomo acende ao encher. Se o ciclo travar,",23)
    txt(40,1319,"um brilho percorre a madeira." if a else "o último gomo pulsa em cinza.",23)
    return im

def main():
    board = Image.new("RGBA",(1536,1584),"#28160f")
    center(board,73,71,zoom(sprite("icons/ant"),2))
    label(board,127,44,"INCREMENTANT    /    ESTUDO DE INTERFACE",22,"#eaaa5a",True)
    label(board,123,94,"Barras de progresso",55,paper,True)
    label(board,1500,82,"MUNDO   +   HUD",24,paper,True,"rm")
    for i,style in enumerate("AB"):
        for w in (16,48,64,14):
            track,empty = layers(style,w,"gold",0,w==14)
            assert not empty.getbbox()
            assert track.size==(w,5 if w==14 else 16)
            for p in (.5,1):
                same,fill = layers(style,w,"gold",p,w==14)
                assert same.tobytes()==track.tobytes() and fill.getbbox()
        panel = card(style)
        board.alpha_composite(panel,(32+752*i,144))
    label(board,768,1543,"Cores por função   /   Alternativa de cor única em dourado para oficina, cria e orvalho. HP e alertas mantêm suas cores.",21,paper,False,"mm")
    board.convert("RGB").save(OUT/"progress_bars_proposal.png")

if __name__ == "__main__":
    main()
