import sys,re
p=sys.argv[1]; s=open(p,encoding='utf-8').read()
s=re.sub(r'^<<<<<<< [^\n]*\n|^=======\n|^>>>>>>> [^\n]*\n','',s,flags=re.M)
open(p,'w',encoding='utf-8',newline='').write(s)
