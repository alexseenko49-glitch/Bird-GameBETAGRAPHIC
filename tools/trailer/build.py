"""Trailer: records every shot from the running game (rec.sh), cuts them to the menu music (120 BPM, a bar is 2 s) and mixes the game's own sounds.
usage: build.py OUT.mp4 WORKDIR DATADIR [WIDTH HEIGHT] [--only cut]     DATADIR holds the settings.json with the graphics preset; finished shots in WORKDIR are kept."""
import os, subprocess, sys
from concurrent.futures import ThreadPoolExecutor
R = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..')); A = R + '/assets/'
arg = [a for a in sys.argv[1:] if not a.startswith('--')]; out, work, data = arg[:3]; W, H = (int(arg[3]), int(arg[4])) if len(arg) > 4 else (1920, 1080)
FPS = 24; JOBS = 2 if W > 1000 else 4; os.makedirs(work, exist_ok=True)
MATCH = '--scene game --set quiet=1 --set matchseed=5 --bird {} --set mode={} --set map={} --set hold={} --set holdat=5 --set attackrepeat=1.0'
CASE = '--scene cases --set case=case_legendary --set open=1 --set drop=1'
# (name, seconds, args of a real game scene or None, start time in it, caption, caption kind)
S = [('dawn', 4), ('eagle_close', 4), ('eagle_takeoff', 4), ('eagle_rise', 4), ('title', 4)]
S += [(b, 1) for b in 'b_parrot b_owl b_toucan b_flamingo b_phoenix b_kingfisher b_puffin b_penguin b_hummingbird b_peafowl'.split()]
S += [(m, 2) for m in 'm_canyon m_coast m_volcano m_lavender m_atoll m_autumn m_savanna m_snow m_forest'.split()]
S += [('g_start', 3, MATCH.format('eagle', 'ranked5v5', 'ruby_autumn', 'W,Space'), 4.0), ('f_clash', 3), ('f_chase', 2)]
S += [('g_case1', 1.5, CASE, 3.4), ('g_case2', 1, CASE, 5.6), ('g_case3', 1.5, CASE, 10.4), ('night', 2), ('friends', 4), ('finale', 8)]
start = {}; t = 0
for s in S: start[s[0]] = t; t += s[1]
END = t
MAPS = dict(m_canyon='ЯНТАРНЫЙ КАНЬОН', m_coast='БЕРЕГ ТЫСЯЧИ ЧАЕК', m_volcano='ПЕПЕЛЬНЫЙ ПИК', m_lavender='ЛАВАНДОВЫЕ ХОЛМЫ', m_atoll='КОРАЛЛОВАЯ КОРОНА', m_autumn='РУБИНОВАЯ ОСЕНЬ', m_savanna='САВАННА ОГНЕННОГО СОЛНЦА', m_snow='СНЕЖНАЯ ОСЕНЬ', m_forest='БЕСКОНЕЧНЫЙ ЛЕС')

def record(s):
    f = f'{work}/{s[0]}.mp4'
    if os.path.exists(f): return
    cmd = [R + '/tools/trailer/rec.sh', s[0], str(s[1]), f + '.tmp.mp4', str(W), str(H), str(FPS), data]
    if len(s) > 2: cmd += ['--'] + s[2].split() + ['--set', f'recfrom={s[3]}', '--set', f'recto={s[3] + s[1]}']
    subprocess.run(cmd); os.rename(f + '.tmp.mp4', f); print('shot', s[0], flush=True)

if '--only' not in sys.argv:
    with ThreadPoolExecutor(JOBS) as ex: list(ex.map(record, S))

k = H / 1080; bold, med = A + 'fonts/Inter-Bold.ttf', A + 'fonts/Inter-Medium.ttf'; cap = []
def text(s, a, b, x, y, size, font=bold, color='white', fade=.25):
    al = f'if(lt(t,{a}),0,if(lt(t,{a + fade}),(t-{a})/{fade},if(lt(t,{b - fade}),1,if(lt(t,{b}),({b}-t)/{fade},0))))'
    cap.append(f"drawtext=fontfile={font}:text='{s}':fontsize={size * k:.0f}:fontcolor={color}:x={x}:y={y}:alpha='{al}':shadowcolor=black@0.55:shadowx={3 * k:.0f}:shadowy={3 * k:.0f}:enable='between(t,{a},{b})'")
left, mid = f'{110 * k:.0f}', '(w-text_w)/2'; low = f'{H - 232 * k:.0f}'; small = f'{H - 128 * k:.0f}'; org = '0xF7B24A'
def section(big, sub, a, b): text(big, a, b, left, low, 78); text(sub, a, b, left, small, 34, med, org)
text('Каждое утро начинается с полёта', 4.6, 7.7, mid, f'{H - 170 * k:.0f}', 46, med, fade=.6)
text('BIRD GAME 1', 16.1, 19.8, mid, f'{H * .40:.0f}', 170, fade=.12); text('СНЯТО НА ДВИЖКЕ ИГРЫ', 16.6, 19.8, mid, f'{H * .40 + 200 * k:.0f}', 36, med, org)
b = start['b_parrot']; section('39 ВИДОВ ПТИЦ', 'У каждого свой полёт', b, b + 10)
for m, n in MAPS.items(): section(n, '10 карт', start[m], start[m] + 2)
b = start['g_start']; section('РЕЙТИНГОВЫЕ БОИ', 'Арены 5 на 5 и дуэли', b + 3, b + 7)
b = start['g_case1']; section('КЕЙСЫ И ОБЛИКИ', 'Только за игровую валюту', b, b + 2.5)
b = start['night']; section('ДЕНЬ И НОЧЬ', 'Живой мир', b, b + 2)
b = start['friends']; section('ИГРАЙ С ДРУЗЬЯМИ', 'Мультиплеер', b, b + 4)
b = start['finale']; text('BIRD GAME 1', b + 2, END, mid, f'{H * .17:.0f}', 170, fade=.5); text('ДЛЯ WINDOWS', b + 3, END, mid, f'{H - 150 * k:.0f}', 44, med, org, fade=.5)

drop = start['title']; N = len(S); inp = []; fl = ''
for i, s in enumerate(S):
    inp += ['-i', f'{work}/{s[0]}.mp4']; fl += f'[{i}:v]fps={FPS},trim=duration={s[1]},setpts=PTS-STARTPTS,tpad=stop_mode=clone:stop_duration=1,trim=duration={s[1]},scale={W}:{H},setsar=1[v{i}];'
fl += ''.join(f'[v{i}]' for i in range(N)) + f'concat=n={N}:v=1:a=0,eq=contrast=1.06:saturation=1.12:gamma=1.04,' + ','.join(cap)
fl += f",fade=t=in:st=0:d=1.2,fade=t=out:st={END - 1.4}:d=1.4,format=yuv420p[v];"
for c in (drop,): fl = fl.replace('format=yuv420p[v];', f"drawbox=x=0:y=0:w=iw:h=ih:color=white@0.55:t=fill:enable='between(t,{c},{c}+0.06)',drawbox=x=0:y=0:w=iw:h=ih:color=white@0.25:t=fill:enable='between(t,{c}+0.06,{c}+0.13)',format=yuv420p[v];")
# sound: (file, time, volume)
g = start; X = [('birds/wild_goose_01', .8, .5), ('birds/wild_goose_03', 2.4, .4), ('birds/eagle_02', 5.6, .8), ('sfx/takeoff_01', 8.0, .7), ('sfx/wing_flap_large_02', 9.0, .6), ('sfx/wing_flap_large_03', 10.2, .5), ('sfx/wind_rush', 12.0, .6), ('sfx/hit_heavy_01', 16.0, .9),
     ('birds/crow_02', 17.4, .4), ('birds/parrot_01', g['b_parrot'], .6), ('birds/snowy_owl_01', g['b_owl'], .6), ('birds/toucan_01', g['b_toucan'], .5), ('birds/penguin_01', g['b_penguin'], .6), ('birds/hummingbird_01', g['b_hummingbird'], .6),
     ('birds/hawk_screech_01', g['m_canyon'] + .2, .5), ('birds/raven_01', g['m_volcano'] + .3, .5), ('birds/parrot_03', g['m_atoll'] + .3, .5), ('birds/falcon_01', g['m_snow'] + .3, .5),
     ('sfx/takeoff_03', g['g_start'] + 1.0, .7), ('sfx/attack_whoosh_heavy_01', g['f_clash'] + .7, .8), ('sfx/hit_heavy_02', g['f_clash'] + 1.02, 1), ('birds/falcon_03', g['f_clash'] + 1.3, .6), ('sfx/attack_whoosh_heavy_02', g['f_chase'] + .7, .7), ('sfx/dodge_01', g['f_chase'] + .9, .8), 
     ('ui/purchase', g['g_case3'], .7), ('birds/snowy_owl_03', g['night'] + .3, .7), ('birds/flock_takeoff_01', g['friends'], .5), ('sfx/wind_rush', g['finale'], .5), ('birds/eagle_01', g['finale'] + 1.4, .7)]
X = [x for x in X if os.path.exists(A + f'audio/{x[0]}.ogg') or print('missing sound', x[0])]
inp += ['-i', A + 'audio/music/main_menu.ogg']; fl += f'[{N}:a]atrim=0:{END},afade=t=out:st={END - 4}:d=4,volume=1.0[m];'
for i, (f, at, v) in enumerate(X): inp += ['-i', A + f'audio/{f}.ogg']; fl += f'[{N + 1 + i}:a]aformat=sample_rates=48000:channel_layouts=stereo,atrim=0:3.5,afade=t=out:st=3:d=0.5,volume={v},adelay={int(at * 1000)}:all=1[s{i}];'
fl += '[m]aformat=sample_rates=48000:channel_layouts=stereo[mm];[mm]' + ''.join(f'[s{i}]' for i in range(len(X))) + f'amix=inputs={len(X) + 1}:duration=first:normalize=0,loudnorm=I=-15:TP=-1.5:LRA=11,aresample=48000,alimiter=limit=0.84:level=disabled[a]'
r = subprocess.run(['ffmpeg', '-v', 'error', '-y'] + inp + ['-filter_complex', fl, '-map', '[v]', '-map', '[a]', '-t', str(END), '-c:v', 'libx264', '-preset', 'slow' if W > 1000 else 'veryfast', '-crf', '23', '-maxrate', '14M', '-bufsize', '28M', '-c:a', 'aac', '-b:a', '192k', '-movflags', '+faststart', out], stderr=subprocess.PIPE, text=True)
if r.returncode: sys.exit('ffmpeg failed: ' + r.stderr[:1500])
print('done', out, END, 's')
