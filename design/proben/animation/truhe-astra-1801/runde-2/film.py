"""Ab Projektwurzel mit python -B .../film.py. Erwartet Clips unter tmp/r2/runXY."""
import sys
sys.dont_write_bytecode = True
import os
import subprocess as sp
from bauen import ROOT, AUDIO, D, T, SR, NAMES, read, track, array, wave

TMP = ROOT / 'tmp/r2'
os.environ['TEMP'] = os.environ['TMP'] = str(ROOT/'tmp/t')
(ROOT/'tmp/t').mkdir(parents=True, exist_ok=True)
FF = ['ffmpeg','-nostdin','-v','error','-y']
FONT = 'C:/Windows/Fonts'
TITLES = dict(a='A    Runde 1', a1='A1    Rücklauf', a2='A2    Atempause', a3='A3    Wirbel')


def scenes(k):
    return '513' if k=='a' else '513f'


def capture():
    def run(*cmd):
        sp.run(cmd, check=True, cwd=ROOT)

    run('git', 'diff', '--exit-code', 'HEAD', '--', 'src')
    for k in TITLES:
        patch = (D.parent if k=='a' else D)/f'{k}.patch'
        run('git', 'apply', patch)
        try:
            run('dotnet', 'build', 'src/SilverAndAsh.Game', '-c', 'Debug', '-m:2',
                '-nodeReuse:false', '-p:NuGetAudit=false', f'-p:RestoreSources={ROOT/"tmp/t"}')
            for scene, name in zip(scenes(k), ('reveal-vampiric','reveal-common','reveal-epic','first-find')):
                dest = TMP/f'run{k}{scene}'
                dest.mkdir()
                run('src/SilverAndAsh.Game/bin/Debug/net10.0/SilverAndAsh.Game.exe',
                    '--clip', f'chest-{name}-clip', '--hidden', '--out', dest)
        finally:
            run('git', 'apply', '-R', patch)


def make():
    sound = array('h')
    parts = []
    unlock = read(AUDIO/'kiste-freigeschaltet.wav')
    for scene in '513f':
        first = scene == 'f'
        n = 3 if first else int(scene)
        hit = 50 + 54*(n-1)
        frames = hit + (117 if first else 67)
        label = 'Epic   /   Erster Fund' if first else NAMES[n]
        for k,title in TITLES.items():
            if scene not in scenes(k):
                continue
            folder, = (TMP/f'run{k}{scene}').glob('chest-*-clip')
            raw = folder/'frames.rgba'
            args = ['-framerate','60']
            if raw.exists():
                assert raw.stat().st_size == frames*1280*720*4
                args += ['-f','rawvideo','-pix_fmt','rgba','-s','1280x720','-i',raw]
            else:
                assert len(list(folder.glob('frame-*.png'))) == frames
                args += ['-i',folder/'frame-%04d.png']
            pcm = read(track(k,n))
            assert len(pcm) == (hit+110)*T
            length = hit + (128 if first else 119)
            pcm.extend([0]*(length*T-len(pcm)))
            if first:
                start = (hit+36)*T
                for i,x in enumerate(unlock):
                    pcm[start+i] += x
            sound.extend(pcm)
            part = TMP/f'shot-{k}{scene}.mp4'
            parts.append("file '"+part.name+"'")
            vf = (f'tpad=stop_mode=clone:stop={length-frames},'
                  'drawbox=y=0:w=iw:h=86:c=0x100f16:t=fill,'
                  'drawbox=y=84:w=iw:h=2:c=0x896948:t=fill,'
                  f"drawtext=fontfile=georgiab.ttf:text='{title}':fontsize=39:fontcolor=0xffdea6:x=42:y=18,"
                  f"drawtext=fontfile=arialbd.ttf:text='{label}':fontsize=28:fontcolor=0xeee6db:x=w-tw-155:y=27,"
                  f"drawtext=fontfile=arial.ttf:text='{len(parts):02} / 15':fontsize=23:fontcolor=0xc6aa85:x=w-tw-36:y=30,"
                  f'fade=out:s={length-10}:n=9')
            sp.run(FF+args+['-vf',vf,'-pix_fmt','yuv420p','-c:v','libx264','-preset','veryfast',
                            '-threads','3','-crf','17','-maxrate','2400k','-bufsize','3600k',
                            '-video_track_timescale','60000',part],check=True,cwd=FONT)
            print(part, len(sound)//T, flush=True)
    with wave.open(str(TMP/'mix.wav'),'wb') as w:
        w.setparams((1,2,SR,0,'NONE',''))
        w.writeframes(array('h',(round(.85*x) for x in sound)))
    playlist = TMP/'shots.txt'
    playlist.write_text('\n'.join(parts)+'\n', encoding='ascii')
    out = D/'hoerprobe.mp4'
    sp.run(FF+['-f','concat','-i',playlist,'-i',TMP/'mix.wav','-c:v','copy',
               '-c:a','aac','-b:a','192k','-movflags','+faststart',out],check=True)
    assert out.stat().st_size < 30000000


if __name__ == '__main__':
    TMP.mkdir(parents=True, exist_ok=True)
    if '--capture' in sys.argv:
        capture()
    make()
    if '--capture' in sys.argv:
        for k in TITLES:
            for scene in scenes(k):
                dest = TMP/f'run{k}{scene}'
                folder, = dest.glob('chest-*-clip')
                for frame in folder.glob('frame-????.png'):
                    frame.unlink()
                folder.rmdir()
                dest.rmdir()
