# GG-LF 原版风格复刻：近黑底 + 阵营色线条符文（plant #5FD07A / human #62A8FF / third #B58CFF）
from PIL import Image, ImageDraw
import os
PAL={'sym':((95,208,122),(22,59,40)),'ark':((98,168,255),(23,43,69)),'obs':((181,140,255),(42,29,69)),'enemy':((224,90,79),(74,23,20))}
ICONS=['sym_amp','sym_sprout','sym_wall','sym_purge','sym_vine','ark_oil','ark_infantry','ark_sniper','ark_elec_amp','ark_shield','obs_acc','obs_marker','obs_frequency','obs_anchor','enemy_prion','enemy_virus','enemy_gearhost']
for name in ICONS:
    key=name.split('_')[0]; col,deep=PAL[key]
    im=Image.new('RGBA',(128,128),(7,10,11,255)); d=ImageDraw.Draw(im)
    d.rounded_rectangle([6,6,122,122],14,fill=deep,outline=col,width=3)
    cx=cy=64
    if key=='sym': d.ellipse([34,34,94,94],outline=col,width=4); d.ellipse([48,48,80,80],outline=col,width=3)
    elif key=='ark': d.rectangle([34,34,94,94],outline=col,width=4); d.rectangle([48,48,80,80],outline=col,width=3)
    elif key=='obs': d.polygon([(64,28),(98,94),(30,94)],outline=col,width=4); d.polygon([(64,48),(84,88),(44,88)],outline=col,width=3)
    else: d.polygon([(64,26),(96,64),(64,102),(32,64)],outline=col,width=4)
    d.ellipse([59,59,69,69],fill=col)
    # per-unit tick marks by hash
    n=sum(name.encode())%5+2
    for i in range(n):
        x=28+i*16; d.line([x,108,x,116],fill=col,width=3)
    for out in ['Assets/Art/Placeholder','Assets/Resources/Art/Placeholder']:
        os.makedirs(out,exist_ok=True); im.save(f'{out}/{name}.png')
print(len(ICONS),'icons')
