"""Pack the fifteen illustrated room emblems, their cast shadows, and the paper curl."""
import math
import random
from pathlib import Path

from PIL import Image, ImageDraw, ImageFilter, ImageOps


ROOT = Path(__file__).resolve().parents[1]
SCALE = 5
CELL = 200


class Paper:
    def __init__(self):
        self.mask = Image.new("L", (100 * SCALE, 100 * SCALE))
        self.draw = ImageDraw.Draw(self.mask)

    @staticmethod
    def points(coords):
        return [(round(x * SCALE), round(y * SCALE)) for x, y in coords]

    def cut(self, points, fill=255):
        self.draw.polygon(self.points(points), fill=fill)

    def stroke(self, points, width=2, fill=255):
        self.draw.line(self.points(points), fill=fill, width=round(width * SCALE), joint="curve")

    def oval(self, x, y, w, h, fill=255):
        self.draw.ellipse(self.points([(x, y), (x+w, y+h)]), fill=fill)


    def curve(self, a, b, c, d, width=3, fill=255):
        path = []
        for step in range(33):
            t = step / 32
            v = 1 - t
            path.append(tuple(v**3*a[j]+3*v*v*t*b[j]+3*v*t*t*c[j]+t**3*d[j] for j in (0,1)))
        self.stroke(path, width, fill)



def card(p,index):
    rng=random.Random(388+index)
    mask=p.mask.resize((CELL,CELL),Image.Resampling.LANCZOS)
    grain=Image.frombytes("L",(CELL,CELL),bytes(rng.randrange(224,256) for _ in range(CELL*CELL)))
    pigment=ImageOps.colorize(grain,black="#413a31",white="#ffffff").convert("RGBA")
    pigment.putalpha(mask)
    return pigment


def extras(sheet):
    # A diffuse pool of lamplight; the selected puppet hangs inside it.
    spot=Image.new("RGBA",(CELL,CELL)); pixels=spot.load()
    rng=random.Random(27)
    for y in range(CELL):
        for x in range(CELL):
            radius=math.hypot((x-100)/99,(y-100)/97)
            fade=max(0,min(1,(1-radius)*4))
            a=int(fade*(.94-.20*min(1,radius))*rng.uniform(.92,1)*255)
            pixels[x,y]=(255,245,203,a)
    sheet.paste(spot,(0,3*CELL))
    # Warm printed underside of the piece of wallpaper that curls across the room view.
    fold=Image.new("RGBA",(500,500)); shadow=ImageDraw.Draw(fold)
    a=(0,0); b=(62,270); c=(272,470); d=(500,500)
    path=[]
    for i in range(501):
        t=i/500;v=1-t
        path.append(tuple(v**3*a[j]+3*v*v*t*b[j]+3*v*t*t*c[j]+t**3*d[j] for j in (0,1)))
    shadow.polygon([(x-5,y+10) for x,y in path],fill=(28,27,20,150))
    fold=fold.filter(ImageFilter.GaussianBlur(8)); draw=ImageDraw.Draw(fold)
    for j in range(160):
        v=j/159
        shade=math.sin(v*math.pi*1.3)
        color=(int(225+25*shade-38*v),int(192+41*shade-47*v),int(135+56*shade-35*v),255)
        draw.line([((1-v)*i+v*x,(1-v)*i+v*y) for i,(x,y) in enumerate(path)],fill=color,width=4)
    sheet.paste(fold.resize((CELL,CELL),Image.Resampling.LANCZOS),(CELL,3*CELL))
    # The little spirit acts as the cursor. Leave a single bright eye punched through the head.
    spirit=Paper()
    spirit.curve((46,29),(45,11),(30,18),(26,6),2.8)
    spirit.curve((45,24),(48,12),(55,14),(57,11),2)
    spirit.cut([(28,35),(35,27),(45,24),(54,24),(65,28),(71,36),(72,42),
                (76,46),(68,49),(64,56),(53,60),(46,61),(37,56),(29,49),(26,41)])
    spirit.oval(58,36,4.8,6.2,0)
    spirit.cut([(45,56),(55,55),(58,66),(67,77),(60,75),(63,82),(55,78),(50,81),
                (45,78),(40,80),(41,76),(33,80),(39,70)])
    spirit.stroke([(47,76),(45,88),(40,90)],3); spirit.stroke([(54,75),(56,86),(61,87)],3)
    sheet.paste(card(spirit,17),(2*CELL,3*CELL))

def gutters(mask, divisions, horizontal):
    # Split at low-ink gutters near each nominal cell boundary. The painted objects
    # have different widths, and some approach the edge of the original grid.
    length = mask.width if horizontal else mask.height
    profile = mask.resize((length,1) if horizontal else (1,length),Image.Resampling.BOX)
    values = list(profile.getdata())
    edges = [0]
    for i in range(1,divisions):
        middle = round(length*i/divisions)
        margin = length//(divisions*8)
        edge = min(range(middle-margin,middle+margin+1),
                   key=lambda x: (sum(values[max(0,x-1):x+2]),abs(x-middle)))
        edges.append(edge)
    return edges+[length]


def pack():
    source = Image.open(ROOT/"LineArt/RoomShadowCutouts.png").convert("RGBA")
    sheet = Image.new("RGBA",(CELL*5,CELL*7))
    mask = source.getchannel("A").point(lambda v: 255 if v>55 else 0)
    rows = gutters(mask,3,False)
    for row in range(3):
        top,bottom = rows[row:row+2]
        columns = gutters(mask.crop((0,top,source.width,bottom)),5,True)
        for col in range(5):
            bounds=(columns[col],top,columns[col+1],bottom)
            art = source.crop(bounds)
            art = art.crop(mask.crop(bounds).getbbox())
            art.thumbnail((182,180),Image.Resampling.LANCZOS)
            emblem=Image.new("RGBA",(CELL,CELL))
            emblem.paste(art,((CELL-art.width)//2,(CELL-art.height)//2))
            sheet.paste(emblem,(col*CELL,row*CELL))
            cast=Image.new("RGBA",emblem.size,"white")
            cast.putalpha(emblem.getchannel("A").filter(ImageFilter.GaussianBlur(5)))
            sheet.paste(cast,(col*CELL,(4+row)*CELL))
    extras(sheet)
    sheet.save(ROOT/"Assets/Resources/RoomPuppets.png",optimize=True)


if __name__=="__main__":
    pack()
