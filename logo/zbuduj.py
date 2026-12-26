# Buduje ikonę programu i obrazki z logo. Wymaga: pip install cairosvg pillow
import cairosvg, io, os
from PIL import Image
os.chdir(os.path.dirname(os.path.abspath(__file__)))
A = '<path fill="{a}" fill-rule="evenodd" d="M44 212V92L92 44H148V108H212V212H164V180H92V212ZM92 108V140H164V108H148V92H108Z"/><rect x="164" y="44" width="48" height="48" fill="{p}"/>'
mark = A.format(a='#F7E516', p='#35E3EE')
def svg(body, box='0 0 256 256', w=256, h=256): return f'<svg xmlns="http://www.w3.org/2000/svg" width="{w}" height="{h}" viewBox="{box}">{body}</svg>'
icon = svg(f'<rect width="256" height="256" rx="52" fill="#0B0D12"/>{mark}')
tight = svg(f'<rect width="256" height="256" rx="44" fill="#0B0D12"/><g transform="translate(128 128) scale(1.24) translate(-128 -128)">{mark}</g>') # małe rozmiary: większy znak
bare = svg(mark, '40 40 176 176', 176, 176)
def png(s, n): return Image.open(io.BytesIO(cairosvg.svg2png(s.encode(), output_width=n, output_height=n))).convert('RGBA')
open('auxel.svg', 'w').write(icon); open('auxel-znak.svg', 'w').write(bare)
png(icon, 512).save('auxel.png'); png(bare, 88).save('logo.png')
sizes = [16, 20, 24, 32, 48, 64, 256]; im = [png(tight if n <= 32 else icon, n) for n in sizes]
im[-1].save('../auxel.ico', sizes=[(n, n) for n in sizes], append_images=im[:-1])
