"""Export the owner's cleared Mixcraft recordings for offline Studio pads.

Uses local FFmpeg; preserves each recording's complete duration and channels.
Rebuilding requires the local source library. Runtime playback needs only WAVs.
"""
import argparse
import hashlib
import json
import re
import subprocess
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT / 'web' / 'sound-effects'
SOURCES = [
    ('Door knock', 'Door Knocker Hits', 'SFXSource'),
    ('Telephone ring', 'Telephone Ringing', 'sound-effects-library.com'),
    ('Doorbell', 'Doorbell', 'SFXSource'),
    ('Footsteps', 'Footsteps Male', 'freesfx.co.uk'),
    ('Rain', 'Rain', 'sound-effects-library.com'),
    ('Thunder', 'Thunder', 'sound-effects-library.com'),
    ('Wind', 'Wind Howling', 'sound-effects-library.com'),
    ('Birds', 'Birds', 'sound-effects-library.com'),
    ('Heartbeat', 'Heart Beat', 'sound-effects-library.com'),
    ('Clock ticking', 'Clock Ticking', 'sound-effects-library.com'),
    ('Church bell', 'Church Bell Distant', 'freesfx.co.uk'),
    ('Applause', 'Audience Applause SFX', 'SFXSource'),
]


def run(args):
    return subprocess.run(args, capture_output=True, text=True, check=True)


def build():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--library', type=Path, default=Path(r'C:\ProgramData\Acoustica\Mixcraft\loops\Sound Effects'))
    parser.add_argument('--ffmpeg', type=Path, default=ROOT / '.tools/ffmpeg/bin/ffmpeg.exe')
    parser.add_argument('--ffprobe', type=Path, default=ROOT / '.tools/ffmpeg/bin/ffprobe.exe')
    args = parser.parse_args()
    # Verify every input first; do not partially replace the bank on a missing file.
    sources = [args.library / (source + '.ogg') for _, source, _ in SOURCES]
    for source in sources:
        if not source.is_file():
            raise FileNotFoundError(source)
    OUT.mkdir(parents=True, exist_ok=True)
    manifest = {'revision': 'recorded-1', 'source': 'Owner-cleared local Mixcraft library recordings',
                'authorization': 'Owner confirmed distribution rights in the task instruction', 'pads': []}
    for index, ((label, source_name, provider), source) in enumerate(zip(SOURCES, sources), 1):
        metadata = json.loads(run([str(args.ffprobe), '-v', 'error', '-show_entries',
                                   'format=duration:stream=sample_rate,channels', '-of', 'json', str(source)]).stdout)
        analysis = run([str(args.ffmpeg), '-hide_banner', '-nostdin', '-i', str(source),
                        '-af', 'volumedetect', '-f', 'null', '-']).stderr
        peak = float(re.search(r'max_volume:\s*(-?[\d.]+) dB', analysis).group(1))
        gain = min(6.0, -3.0 - peak)
        destination = OUT / f'pad-{index}.wav'
        run([str(args.ffmpeg), '-hide_banner', '-loglevel', 'error', '-nostdin', '-y', '-i', str(source),
             '-map_metadata', '-1', '-af', f'volume={gain:.2f}dB', '-c:a', 'pcm_s16le', str(destination)])
        manifest['pads'].append({'pad': index, 'name': label, 'file': destination.name, 'source': source.name,
                                 'provider': provider, 'duration': round(float(metadata['format']['duration']), 3),
                                 'channels': metadata['streams'][0]['channels'],
                                 'sampleRate': int(metadata['streams'][0]['sample_rate']), 'gainDb': round(gain, 2),
                                 'sourceSha256': hashlib.sha256(source.read_bytes()).hexdigest(),
                                 'sha256': hashlib.sha256(destination.read_bytes()).hexdigest()})
        print(f'{index:02d} {label}: {source.name} ({provider})')
    (OUT / 'manifest.json').write_text(json.dumps(manifest, indent=2) + '\n', encoding='utf-8')


if __name__ == '__main__':
    build()
