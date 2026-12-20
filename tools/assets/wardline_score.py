"""Render, master and measure the Wardline 2157 score using a local ACE-Step server.

Pass a separate loopback port to the native acestep.cpp server and put FFmpeg on PATH.
Raw generation and job receipts live outside the game folder. Run --pilots before the full batch.
The report describes decoded artifacts. Audition the two playlists separately.
"""

from __future__ import annotations

import argparse
import hashlib
import json
import math
import os
import subprocess
import time
from dataclasses import dataclass
from pathlib import Path
from urllib.error import HTTPError
from urllib.request import ProxyHandler, Request, build_opener

import numpy as np

from audit_audio import measure

REPO = Path(__file__).resolve().parents[2]
OUTPUT = REPO / 'AxiomForce/Assets/AxiomForce/Resources/assets/music/wardline'
REPORT = REPO / 'docs/wardline_score_production.json'
AUDITION = REPO / '.validation/wardline-soundtrack-audition'
MODEL = 'acestep-v15-turbo-Q5_K_M.gguf'
RATE = 48_000
WRAP_SECONDS = .04
CREDITS_MASTER_VERSION = 2


@dataclass(frozen=True)
class Cue:
    """Music brief and explicit ACE-Step synthesis inputs for one stable game cue."""

    id: str
    title: str
    bpm: int
    duration: int
    seed: int
    key: str
    caption: str

    @property
    def target(self) -> float:
        """Dialogue beds use a lower reference level to preserve headroom for speech."""
        return -36.0 if self.id.startswith('cinematic-') else -29.0

    @property
    def loops(self) -> bool:
        """Credits alone have an ending and play through once."""
        return self.id != 'credits'

    def request(self) -> dict:
        """Build a deterministic native ACE-Step request without a language model."""
        return {'caption': self.caption, 'bpm': self.bpm, 'duration': self.duration,
                'seed': self.seed, 'keyscale': self.key, 'lyrics': '[Instrumental]',
                'timesignature': '4', 'output_format': 'wav16', 'synth_model': MODEL,
                'inference_steps': 8, 'guidance_scale': 1, 'shift': 3}


MISSION_LOOP = (' Start on the groove, repeat eight-bar phrases, return to opening '
                'harmony and drums for an unbroken loop. No voices, fade, big intro or final crash.')
BED_LOOP = (' Stable opening and ending harmony, center clear for speech. No voices, drums, '
            'sharp attacks or final crash.')

CUES = (
    Cue('mission-01', 'Ghost in the Gridlock', 136, 116, 2157101, 'D minor',
        'Original instrumental cyberpunk action-platformer score, swung neon breakbeat, hard snare '
        'ghost notes, rubber sub bass and rain-bright FM plucks. A D-F-E-A four-note figure, '
        'short short long short, passes from pluck to bass.' + MISSION_LOOP),
    Cue('mission-02', 'The Concrete Wildfire', 142, 116, 2157102, 'D minor',
        'Instrumental industrial breakbeat, shuffling syncopated kicks and iron plate snares, '
        'grinding broken bass and detuned warning synths. D-F-E-A short short long short on muted '
        'oscillators between snare phrases.' + MISSION_LOOP),
    Cue('mission-03', 'Neon Rust and Data Dust', 148, 116, 2157103, 'G minor',
        'Instrumental rusted electro breakbeat, rail-joint clicks and close drum breaks, '
        'crushed electric bass and glass arpeggios. A short-short-long-short G-B-flat-A-D figure '
        'loops across the stereo field.' + MISSION_LOOP),
    Cue('mission-04', 'Shattered Aegis', 132, 116, 2157104, 'D minor',
        'Instrumental industrial boss breakbeat, heavy floor toms, distorted gated bass and broken '
        'synth-brass chords. D-F-E-A short short long short rings on a hollow iron bell while tight '
        'drum cuts keep the pulse moving.' + MISSION_LOOP),
    Cue('mission-05', 'Names Without Numbers', 114, 116, 2157105, 'D minor',
        'Instrumental dark electro infiltration score. Vented machine grooves, close mechanical ticks, '
        'narrow analog bass and uneasy detuned square notes. D-F-E-A short short long short appears '
        'in the low register, with space around each note.' + MISSION_LOOP),
    Cue('mission-06', 'Cyber-Grave Labs', 126, 116, 2157106, 'F minor',
        'Instrumental machinery techno for salvage laboratories, damp hydraulic thumps, granular breathing '
        'filters, short circuit glitches and submerged bass. F-A-flat-G-C short short long short on '
        'a brittle resonator above the rhythm.' + MISSION_LOOP),
    Cue('mission-07', 'The Foundry Forge', 140, 116, 2157107, 'D minor',
        'Instrumental dark industrial electro, pneumatic metal strikes, tuned hammer patterns and '
        'hard saw-bass octaves. D-F-E-A short short long short on low synth brass, answered by '
        'pitched steel, with a dense urgent half-time feel.' + MISSION_LOOP),
    Cue('mission-08', 'Stratos Docks', 128, 116, 2157108, 'A minor',
        'Instrumental electronic-orchestral score for exposed freight platforms, an open string '
        'ostinato and suspended horn notes over uneven crate percussion, stuttering drums and shifting '
        'sub bass. A-C-B-E short short long short on a lonely sonar lead across the wide mix.' + MISSION_LOOP),
    Cue('mission-09', 'Spire Outer Hull', 134, 116, 2157109, 'D minor',
        'Instrumental wide electronic-orchestral action, arcing string harmonics and running sequencer '
        'octaves above spare cinematic drums. D-F-E-A short short long short in high tremolo strings '
        'with an open stereo sound and a clear rhythmic center.' + MISSION_LOOP),
    Cue('mission-10', 'The Cyber-Nexus', 138, 116, 2157110, 'E minor',
        'Instrumental electronic-orchestral action score, contrapuntal electronic pulses, granular '
        'glass counterlines, wide string ostinato and kinetic low drums. E-G-F-sharp-B short short '
        'long short answered by clipped synth chords.' + MISSION_LOOP),
    Cue('mission-11', 'The Apex Bastion', 130, 124, 2157111, 'D minor',
        'Instrumental electronic-orchestral siege music, broad stopped horns, narrow glitch percussion, '
        'steady gated analog bass and sharp spiccato strings. D-F-E-A short short long short, both '
        'in the horn melody and as a clipped arpeggio.' + MISSION_LOOP),
    Cue('mission-12', 'Judgment Day', 144, 116, 2157112, 'D minor',
        'Original instrumental electronic-orchestral finale. Polyrhythmic battery and glass synth '
        'arpeggios under virtuosic strings and dark wide brass chords. D-F-E-A short short long short '
        'becomes a full unison counter to the fast percussion.' + MISSION_LOOP),
    Cue('cinematic-act-1', 'Street Signal', 70, 76, 2157121, 'D minor',
        'Original sparse instrumental dialogue underscore for street-level cyberpunk resistance, '
        'understated glass felt piano and warm filtered pads. Slow D-F-E-A four-note signal, short '
        'short long short, mostly low and distant, center clear for speech. Stable opening and ending '
        'harmony, no vocals, drums, sharp attacks or final crash.'),
    Cue('cinematic-act-2', 'Below the Register', 64, 76, 2157122, 'D minor',
        'Instrumental dialogue underscore, uneasy dark synth swells and soft machine resonances, '
        'long static notes over a very low pedal. D-F-E-A short short long short appears only '
        'as a rounded shadow in the bass.' + BED_LOOP),
    Cue('cinematic-act-3', 'Beneath the Skyglass', 68, 76, 2157123, 'D minor',
        'Instrumental dialogue underscore, open string harmonics and lonely high piano with soft low '
        'analog drones. Long breaths around the D-F-E-A short short long short sign in low strings; '
        'quiet orchestral width without crescendos.' + BED_LOOP),
    Cue('menu', 'Wardline Signal', 86, 78, 2157131, 'D minor',
        'Original subdued instrumental main menu theme. One D-F-E-A short short long short signal '
        'on soft glass electric keys, answered by a warm bass pedal and distant filtered drums. '
        'Four stable chords, repeating eight-bar phrases, immediate soft pulse, continuous dynamic level '
        'for loading and navigation. Seamless loop, no vocals or fade.'),
    Cue('exploration', 'Rain Between Buildings', 92, 78, 2157132, 'G minor',
        'Instrumental street exploration score, warm restrained trip-hop rim clicks, brushed cymbals, '
        'sub bass and slow rainy chords. G-B-flat-A-D short short long short on a distant '
        'glass lead. Immediate relaxed groove, same opening and ending harmony, continuous loop, no voices.'),
    Cue('side-operation', 'Back Channel', 120, 78, 2157133, 'D minor',
        'Instrumental side-operation groove, clipped drums with reedy analog bass and tucked-in metallic '
        'percussion, tactical rather than bombastic. D-F-E-A short short long short on an FM gate; '
        'return to the opening drum groove for a continuous loop, no vocals or fade.'),
    Cue('results', 'After Contact', 86, 75, 2157134, 'D minor',
        'Instrumental results-screen background underneath a separate fanfare. Sparse warm Rhodes, '
        'soft bass and gentle syncopated percussion, low mids left open. D-F-E-A short short long short '
        'as a quiet reply, no lead brass or prominent melody. Seamless loop, no voices or fade.'),
    Cue('act-card', 'Wardline Passage', 80, 74, 2157135, 'D minor',
        'Instrumental chapter card music, an immediate slow electronic pulse with broad low strings and '
        'shimmering glass overtones. D-F-E-A short short long short marks each phrase, no sharp transient '
        'or long intro, same beginning and ending harmony, loopable and no voices.'),
    Cue('credits', 'Signal at First Light', 78, 45, 2157136, 'D minor',
        'Original instrumental end credits score in a complete 45-second form. D-F-E-A short short long '
        'short on felt piano first, answered by warm bowed strings and a soft analog bass pulse. Last '
        'phrase relaxes the motif into a hopeful D-major chord and a short natural room decay. '
        'No voice, hard cutoff, loud percussion, or trailer hits.'),
)
PILOTS = frozenset(('mission-01', 'cinematic-act-1'))


class Renderer:
    """Connect to the explicitly selected local renderer and persist raw job receipts."""

    def __init__(self, port: int, cache: Path):
        """Pin HTTPS proxy bypass and a literal loopback address for cue submissions."""
        self.base = f'http://127.0.0.1:{port}'
        self.cache = cache
        self.http = build_opener(ProxyHandler({}))
        if self.json('/health')['status'] != 'ok':
            raise RuntimeError('ACE-Step returned an unhealthy state')
        self.properties = self.json('/props')
        if MODEL not in self.properties['models']['dit']:
            raise RuntimeError(f'The loopback renderer is missing {MODEL}')

    def json(self, path: str, payload: dict | None = None) -> dict:
        """Read a local JSON reply, or POST one native synthesis request."""
        data = json.dumps(payload).encode() if payload is not None else None
        request = Request(self.base + path, data, {'Content-Type': 'application/json'})
        with self.http.open(request, timeout=60) as response:
            return json.load(response)

    def enqueue(self, cue: Cue) -> dict:
        """Submit new work, or recover the receipt for matching audio or a live job."""
        receipt_path = self.cache / f'{cue.id}.request.json'
        request = cue.request()
        receipt = json.loads(receipt_path.read_text(encoding='utf-8-sig')) if receipt_path.exists() else {}
        if receipt.get('generation') == request:
            if (self.cache / f'{cue.id}.wav').exists():
                return receipt
            try:
                if self.json('/job?id=' + receipt['job_id'])['status'] not in ('failed', 'cancelled'):
                    return receipt
            except HTTPError as error:
                if error.code != 404:
                    raise
        receipt = {'job_id': self.json('/synth', request)['id'], 'generation': request,
                   'engine_version': self.properties['version'], 'models': self.properties['models']}
        (self.cache / f'{cue.id}.wav').unlink(missing_ok=True)
        receipt_path.write_text(json.dumps(receipt, indent=2) + '\n', encoding='utf-8')
        return receipt

    def render(self, cue: Cue, receipt: dict) -> tuple[Path, dict]:
        """Reuse matching raw audio, or wait for the submitted job and save its WAV."""
        wav = self.cache / f'{cue.id}.wav'
        if wav.exists():
            return wav, receipt
        job = '/job?id=' + receipt['job_id']
        deadline = time.monotonic() + 30 * 60
        while time.monotonic() < deadline:
            state = self.json(job)
            if state['status'] == 'done':
                break
            if state['status'] in ('failed', 'cancelled'):
                raise RuntimeError(f'{cue.id}: {state}')
            time.sleep(3)
        else:
            raise TimeoutError(f'{cue.id}: generation did not finish in 30 minutes')

        multipart = subprocess.check_output(['curl', '--noproxy', '*', '--fail', '--silent',
                                             '--show-error', '--retry', '2', '--max-time', '120',
                                             self.base + job + '&result=1'])
        # One request returns one WAV followed by a latent tensor. Match the binary-safe
        # multipart delimiter so RIFF data is never decoded as text.
        boundary = multipart.split(b'\r\n', 1)[0]
        audio = multipart.split(b'\r\n\r\n', 1)[1].split(b'\r\n' + boundary, 1)[0]
        if audio[:4] != b'RIFF':
            raise ValueError(f'{cue.id}: expected a WAV from ACE-Step')
        pending = wav.with_suffix('.pending')
        pending.write_bytes(audio)
        pending.replace(wav)
        receipt['engine_version'] = self.properties['version']
        receipt['models'] = self.properties['models']
        receipt_path = self.cache / f'{cue.id}.request.json'
        receipt_path.write_text(json.dumps(receipt, indent=2) + '\n', encoding='utf-8')
        return wav, receipt


def decode(path: Path) -> np.ndarray:
    """Return 48 kHz interleaved stereo samples from the input file as floating point."""
    sound = subprocess.check_output(['ffmpeg', '-v', 'error', '-i', str(path), '-ar', str(RATE),
                                     '-ac', '2', '-f', 'f32le', '-'])
    return np.frombuffer(sound, dtype='<f4').reshape((-1, 2))


def encode(pcm: np.ndarray, path: Path, *formatting: str) -> None:
    """Encode stereo float samples with FFmpeg and surface any encoding failure."""
    subprocess.run(['ffmpeg', '-v', 'error', '-y', '-f', 'f32le', '-ar', str(RATE),
                    '-ac', '2', '-i', '-', *formatting, str(path)],
                   input=np.asarray(pcm, dtype='<f4').tobytes(), check=True)


def root_mean_square(samples: np.ndarray) -> float:
    """Measure the local signal's energy for edge selection and seam diagnostics."""
    return float(np.sqrt(np.mean(samples ** 2)))


def loop_slice(cue: Cue, pcm: np.ndarray) -> tuple[np.ndarray, int, int]:
    """Trim to a whole-bar region and splice a short equal-power overlap across the wrap."""
    block = RATE // 20
    blocks = pcm[:len(pcm) // block * block].reshape(-1, block, 2)
    levels = np.sqrt(np.mean(blocks ** 2, axis=(1, 2)))
    # Sparse beds can have a quieter sustaining phrase at the end. Keep it eligible
    # while still trimming the near-silent padding that the renderer can append.
    active = np.flatnonzero(levels > max(float(np.max(levels)) * .025, 0.0002))
    if not active.size:
        raise ValueError(f'{cue.id}: ACE-Step returned a silent render')
    first = max(1, int(active[0]) - 1)
    start = first * block
    wrap = round(WRAP_SECONDS * RATE)
    minimum, maximum = (100, 120) if cue.id.startswith('mission-') else (60, 90)
    bar = 240 / cue.bpm
    upper = min(maximum, (int(active[-1]) * block - start - wrap) / RATE)
    if upper < minimum:
        raise ValueError(f'{cue.id}: only {upper:.2f} active seconds available')

    # Compare nearby full bars and prefer a steady level across the wrap. The waveform splice
    # removes the click but cannot itself preserve the pulse across a musically mismatched cut.
    seconds = [count * bar for count in range(math.ceil(minimum / bar), math.floor(upper / bar) + 1)]
    head = root_mean_square(pcm[start:start + block * 4])

    def cost(duration: float) -> float:
        """Favor edge-energy agreement, then longer captures when energies are comparable."""
        end = start + wrap + round(duration * RATE)
        tail = root_mean_square(pcm[end - block * 4:end])
        mismatch = abs(math.log((tail + .0001) / (head + .0001)))
        return mismatch + (upper - duration) * .015

    # If the eligible audio window fits no full bar at the requested tempo, keep the
    # active endpoint. The decoded wrap checks still apply to the shorter edit.
    duration = min(seconds, key=cost) if seconds else upper
    end = start + wrap + round(duration * RATE)
    region = pcm[start:end]
    phase = np.linspace(0, np.pi / 2, wrap, dtype=np.float32)[:, None]
    mix = region[-wrap:] * np.cos(phase) + region[:wrap] * np.sin(phase)
    return np.concatenate((region[wrap:-wrap], mix)), start, end


def write_seam(cue_id: str, pcm: np.ndarray) -> None:
    """Write a three-second lossless excerpt with the decoded loop edge in its center."""
    count = round(1.5 * RATE)
    excerpt = np.concatenate((pcm[-count:], pcm[:count]))
    encode(excerpt, AUDITION / 'seams' / f'{cue_id}.wav', '-c:a', 'pcm_s16le')


def credits_slice(pcm: np.ndarray) -> tuple[np.ndarray, int, float]:
    """Use the generated cadence and reverb in a 45-second, pitch-preserving closing edit."""
    frames = 45 * RATE
    block = RATE // 10
    blocks = pcm[:len(pcm) // block * block].reshape(-1, block, 2)
    levels = np.sqrt(np.mean(blocks ** 2, axis=(1, 2)))
    active = np.flatnonzero(levels > max(float(np.max(levels)) * .025, 0.0002))
    if not active.size:
        raise ValueError('ACE-Step returned a silent credits render')
    # Keep a natural decay after the last phrase without stretching the original's
    # very quiet floor into a long pause before the return to the main menu.
    end = min(len(pcm), int(active[-1] + 1) * block + round(1.5 * RATE))
    tempo = min(1.0, end / frames)
    if tempo < .8:
        raise ValueError('Credits music ended too early for a gentle retime')
    conditioning = f'atempo={tempo:.9f},apad=whole_len={frames},atrim=end_sample={frames}'
    encoded = subprocess.run(['ffmpeg', '-v', 'error', '-f', 'f32le', '-ar', str(RATE), '-ac', '2',
                              '-i', '-', '-af', conditioning, '-f', 'f32le', '-'],
                             input=np.asarray(pcm[:end], dtype='<f4').tobytes(),
                             capture_output=True, check=True).stdout
    mixed = np.frombuffer(encoded, dtype='<f4').reshape(-1, 2).copy()
    fade = round(RATE * .65)
    mixed[-fade:] *= np.linspace(1, 0, fade, dtype=np.float32)[:, None] ** 2
    return mixed, end, tempo


def master(cue: Cue, source: Path, cache: Path, receipt: dict) -> dict:
    """Master one clip, then audit the real Vorbis decode before publishing it to the game."""
    pcm = decode(source)
    if cue.loops:
        mixed, start, end = loop_slice(cue, pcm)
        edit = {}
    else:
        start = 0
        mixed, end, tempo = credits_slice(pcm)
        edit = {'credits_master_version': CREDITS_MASTER_VERSION,
                'pitch_preserving_tempo_scale': round(tempo, 6), 'tail_fade_seconds': .65}

    intermediate = cache / f'{cue.id}.master.wav'
    encode(mixed, intermediate, '-c:a', 'pcm_f32le')
    loudness = measure(intermediate)
    gain = min(cue.target - loudness['loudness_lufs'], -1.3 - loudness['true_peak_dbtp'])
    pending = cache / f'{cue.id}.ogg'
    encode(mixed * 10 ** (gain / 20), pending, '-c:a', 'libvorbis', '-q:a', '6')
    metrics = measure(pending)
    decoded = decode(pending)
    duration = len(decoded) / RATE
    expected = (100, 120) if cue.id.startswith('mission-') else ((60, 90) if cue.loops else (44.5, 45.1))
    if (not expected[0] <= duration <= expected[1]
            or abs(metrics['loudness_lufs'] - cue.target) > .4
            or metrics['true_peak_dbtp'] > -1):
        raise ValueError(f'{cue.id}: decoded master failed level or duration checks: {metrics}')

    seam = None
    if cue.loops:
        seam = float(np.max(np.abs(decoded[-1] - decoded[0])))
        if seam > .025:
            raise ValueError(f'{cue.id}: decoded wrap sample delta {seam:.5f} exceeds .025')
        write_seam(cue.id, decoded)
    dest = OUTPUT / pending.name
    staged = OUTPUT / f'.{cue.id}.tmp'
    staged.write_bytes(pending.read_bytes())
    staged.replace(dest)
    return {'cue_id': cue.id, 'title': cue.title, **receipt, **edit,
            'source_start_seconds': round(start / RATE, 6), 'source_end_seconds': round(end / RATE, 6),
            'source_sha256': hashlib.sha256(source.read_bytes()).hexdigest(),
            'duration_seconds': round(duration, 6), 'target_lufs': cue.target,
            'integrated_lufs': metrics['loudness_lufs'], 'true_peak_dbtp': metrics['true_peak_dbtp'],
            'master_gain_db': round(gain, 4), 'wrap_overlap_seconds': WRAP_SECONDS if cue.loops else 0,
            'max_boundary_sample_delta': seam, 'sha256': hashlib.sha256(dest.read_bytes()).hexdigest(),
            'source_ogg_bytes': dest.stat().st_size}


def playlists(entries: list[dict]) -> None:
    """Write relative playlists for the finished masters and separate lossless loop excerpts."""
    tracks, seams = ['#EXTM3U'], ['#EXTM3U']
    for entry in entries:
        cue = entry['cue_id']
        path = os.path.relpath(OUTPUT / f'{cue}.ogg', AUDITION).replace(os.sep, '/')
        tracks.extend((f'#EXTINF:{entry["duration_seconds"]:.2f},{entry["title"]}', path))
        if entry['max_boundary_sample_delta'] is not None:
            if not (AUDITION / 'seams' / f'{cue}.wav').exists():
                write_seam(cue, decode(OUTPUT / f'{cue}.ogg'))
            seams.extend((f'#EXTINF:3,{entry["title"]} wrap', f'seams/{cue}.wav'))
    (AUDITION / 'full-tracks.m3u8').write_text('\n'.join(tracks) + '\n', encoding='utf-8')
    (AUDITION / 'loop-seams.m3u8').write_text('\n'.join(seams) + '\n', encoding='utf-8')


def main() -> None:
    """Render the pilot pair or resume the batch and checkpoint verified cues as they finish."""
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--port', type=int, default=18003)
    parser.add_argument('--cache', type=Path, required=True)
    parser.add_argument('--pilots', action='store_true')
    args = parser.parse_args()
    args.cache.mkdir(parents=True, exist_ok=True)
    OUTPUT.mkdir(parents=True, exist_ok=True)
    (AUDITION / 'seams').mkdir(parents=True, exist_ok=True)
    renderer = Renderer(args.port, args.cache)
    current = json.loads(REPORT.read_text(encoding='utf-8')) if REPORT.exists() else {'tracks': []}
    records = {entry['cue_id']: entry for entry in current['tracks']}
    if not args.pilots and not PILOTS <= records.keys():
        parser.error('Render and validate both pilots before starting the full run.')
    pending = []
    for cue in CUES:
        if args.pilots and cue.id not in PILOTS:
            continue
        dest = OUTPUT / f'{cue.id}.ogg'
        record = records.get(cue.id)
        credits_current = cue.loops or (record and record.get('credits_master_version') == CREDITS_MASTER_VERSION)
        if record and credits_current and record['generation'] == cue.request() and dest.exists():
            if hashlib.sha256(dest.read_bytes()).hexdigest() == record['sha256']:
                continue
        pending.append(cue)

    if not args.pilots:
        # Deliver the one-shot and shared cues early so the game can exercise the front-end
        # routes while the longer mission tracks are still rendering.
        pending.sort(key=lambda cue: (cue.id.startswith('mission-'), cue.id != 'credits'))

    # Keep the GPU working while FFmpeg masters the previous cue without queuing
    # an entire soundtrack in the server's in-memory result store.
    for index, cue in enumerate(pending):
        receipt = renderer.enqueue(cue)
        if index + 1 < len(pending):
            renderer.enqueue(pending[index + 1])
        print(f'Rendering {cue.id} ({cue.title})', flush=True)
        wav, receipt = renderer.render(cue, receipt)
        records[cue.id] = master(cue, wav, args.cache, receipt)
        current['tracks'] = [records[item.id] for item in CUES if item.id in records]
        # A replaced clip needs a fresh import measurement before the total is meaningful.
        current.pop('compressed_bytes', None)
        report_stage = REPORT.with_suffix('.json.tmp')
        report_stage.write_text(json.dumps(current, indent=2) + '\n', encoding='utf-8')
        report_stage.replace(REPORT)
        playlists(current['tracks'])
        print(f'Verified {cue.id}: {records[cue.id]["duration_seconds"]:.2f} s, '
              f'{records[cue.id]["integrated_lufs"]} LUFS', flush=True)
    if not pending:
        playlists(current['tracks'])


if __name__ == '__main__':
    main()
