import sys, os, glob, re, datetime
from PIL import Image
src = r'C:\Users\GAME\Documents\Mount and Blade II Bannerlord\CrashScribe\zdjecia\raport618'
out, a, b = sys.argv[1], sys.argv[2], sys.argv[3]
d = datetime.date.today().isoformat()
ta = datetime.datetime.strptime(d+' '+a,'%Y-%m-%d %H%M%S').timestamp()
tb = datetime.datetime.strptime(d+' '+b,'%Y-%m-%d %H%M%S').timestamp()
os.makedirs(out, exist_ok=True); n=0
for f in sorted(glob.glob(os.path.join(src,'raport618-*.png'))):
    m = os.path.getmtime(f)
    if m < ta or m >= tb: continue
    nm = re.sub(r'-\d{6}\.png$','',os.path.basename(f)).replace('raport618-','')
    try: im = Image.open(f).convert('RGB')
    except Exception as e: print('ZLE', nm, e); continue
    im.resize((1920,1080), Image.LANCZOS).save(os.path.join(out, nm+'.jpg'), quality=85); n+=1
print(out, n)
