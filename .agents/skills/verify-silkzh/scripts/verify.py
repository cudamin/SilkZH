"""Build a clean SilkZH snapshot and exercise it in a disposable Windows runtime."""
import argparse
from contextlib import contextmanager
import hashlib
import json
import os
from pathlib import Path
import shutil
import subprocess
import tempfile
import time
import uuid

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[3]
GAME = 'Hollow Knight Silksong'
STEAM = Path(r'C:\Program Files (x86)\Steam\steamapps\common') / GAME
RUNTIME = Path(tempfile.gettempdir()) / 'SilkZH-80da5b5-check'
SAVES = Path.home() / 'AppData/LocalLow/Team Cherry' / GAME
DOTNET = shutil.which('dotnet') or str(Path.home() / '.dotnet/dotnet.exe')
SOURCE = 'https://api.nuget.org/v3/index.json'
DATA = GAME + '_Data'
CORE = 'BepInEx/core'
PLUGINS = 'BepInEx/plugins'
DEPS = [f'{PLUGINS}/SSMP/BouncyCastle.Cryptography.dll',
        *(f'{PLUGINS}/BossRule/{name}' for name in ('BossRule.dll', 'bosses.json', 'cutscenes.json'))]
FILES = [GAME + '.exe', 'UnityPlayer.dll', 'Galaxy64.dll', 'GalaxyCSharpGlue.dll',
         'winhttp.dll', 'doorstop_config.ini', *DEPS]
TREES = [DATA, 'MonoBleedingEdge', 'D3D12', CORE]


def sha(path):
    with path.open('rb') as stream:
        return hashlib.file_digest(stream, 'sha256').hexdigest()


def save_state():
    return {p.relative_to(SAVES).as_posix(): sha(p) for p in SAVES.rglob('*')
            if p.is_file() and p.name.lower().endswith(('.dat', '.modsav', '.json', '.bak', '.bak1'))}


def check_idle(wait=0):
    deadline = time.monotonic() + wait
    while True:
        result = subprocess.run(['tasklist.exe', '/FI', f'IMAGENAME eq {GAME}.exe', '/FO', 'CSV', '/NH'],
                                check=True, stdout=subprocess.PIPE)
        if (GAME + '.exe').lower().encode() not in result.stdout.lower():
            return
        if time.monotonic() >= deadline:
            raise RuntimeError('A game is already running. Leave it alone and retry after it exits.')
        time.sleep(2)


@contextmanager
def exclusive_runtime():
    # A per-user Windows lock closes the gap between checking for a game and
    # launching the disposable copy. Windows releases it if the driver exits.
    import msvcrt
    with (Path(tempfile.gettempdir()) / 'silkzh-verify.lock').open('a+b') as guard:
        deadline = time.monotonic() + 420
        while True:
            try:
                guard.seek(0)
                msvcrt.locking(guard.fileno(), msvcrt.LK_NBLCK, 1)
                break
            except OSError:
                if time.monotonic() >= deadline:
                    raise
                time.sleep(2)
        try:
            check_idle(300)
            yield
        finally:
            guard.seek(0)
            msvcrt.locking(guard.fileno(), msvcrt.LK_UNLCK, 1)


def doctor(args):
    check_idle(0 if args.doctor else 300)
    sdk = subprocess.check_output([DOTNET, '--list-sdks'], text=True).splitlines()
    if not any(v.startswith('10.') for v in sdk):
        raise RuntimeError('Install .NET SDK 10')
    managed = f'{DATA}/Managed/Assembly-CSharp.dll'
    for folder, required in [(args.game, [managed, CORE + '/BepInEx.dll', DEPS[0]]),
                             (args.runtime, [managed, CORE + '/BepInEx.dll', *FILES])]:
        for name in required:
            if not (folder / name).is_file():
                raise FileNotFoundError(folder / name)
    if args.runtime.resolve() == args.game.resolve():
        raise RuntimeError('Select the separate GOG runtime for batch testing')
    for tree in TREES:
        path = args.runtime / tree
        if not path.is_dir() or path.is_symlink() or path.is_junction():
            raise RuntimeError(f'Expected a real runtime directory: {path}')
    if shutil.disk_usage(tempfile.gettempdir()).free < 12 * 1024**3:
        raise RuntimeError('Allow 12 GiB free on the temporary volume')
    return dict(sdk=sdk, game=str(args.game), runtime=str(args.runtime),
                steamManaged=sha(args.game / managed), runtimeManaged=sha(args.runtime / managed),
                bossRule=sha(args.runtime / DEPS[1]), players=args.players, mode=args.mode)


def run(args, proof, scratch, report):
    def dotnet(tag, *argv):
        with (proof / f'{tag}.log').open('wb') as log:
            log.write((subprocess.list2cmdline([DOTNET, *argv]) + '\n').encode())
            log.flush()
            result = subprocess.run([DOTNET, *argv], cwd=scratch, stdout=log, stderr=subprocess.STDOUT,
                                    env={**os.environ, 'DOTNET_CLI_UI_LANGUAGE': 'en-US'}, timeout=240)
            report[tag] = result.returncode
            result.check_returncode()

    src = scratch / 'src'
    def ignore_generated(folder, names):
        skip = shutil.ignore_patterns('obj', 'bin', '.git', '*.dll', '*.exe')(folder, names)
        if Path(folder) == ROOT / 'src/Refs':
            skip.add('refs')
        return skip

    shutil.copytree(ROOT / 'src', src, ignore=ignore_generated)
    inputs = {p.relative_to(scratch).as_posix(): sha(p) for p in src.rglob('*') if p.is_file()}
    (proof / 'sources.json').write_text(json.dumps(inputs, indent=2), encoding='utf-8')
    tests = 'src/SSMP/SSMP.Tests/SSMP.Tests.csproj'
    common = ('-c', 'Release', '-v:q', '--disable-build-servers')
    restore = ('--source', SOURCE, '-p:NuGetAudit=false')
    cap = f'-p:Players={args.players}'
    dotnet('references', 'build', 'src/Refs/Refs.csproj', *common, *restore)
    dotnet('prepare', 'src/Refs/bin/Release/net10.0/Refs.dll', str(args.game))
    dotnet('build', 'build', 'src/SSMP/SSMP/LocalZH.csproj', *common, *restore, cap, f'-p:GameDir={args.game}')
    dotnet('restore', 'restore', tests, '-p:TargetFramework=net10.0', *restore)
    dotnet('unit', 'test', tests, *common, '--no-restore', '-p:TargetFramework=net10.0', cap,
           '--logger', 'trx;LogFileName=unit.trx', '--results-directory', str(proof))
    from xml.etree import ElementTree
    counters = ElementTree.parse(proof / 'unit.trx').find('.//{*}Counters').attrib
    report['tests'] = {k: int(counters[k]) for k in ('total', 'passed', 'failed', 'notExecuted')}
    if not report['tests']['total'] or report['tests']['total'] != report['tests']['passed']:
        raise RuntimeError('Check unit.trx for missing, failed or skipped tests')

    game = scratch / 'run'
    for name in FILES:
        (game / name).parent.mkdir(parents=True, exist_ok=True)
        shutil.copy2(args.runtime / name, game / name)
    for tree in TREES:
        shutil.copytree(args.runtime / tree, game / tree)
    dll = scratch / f'build/{args.players}/SSMP.dll'
    target = game / PLUGINS / 'SSMP/SSMP.dll'
    shutil.copy2(dll, target)
    report['dll'] = sha(dll)
    if sha(target) != report['dll']:
        raise RuntimeError('Installed plugin differs from new build')
    probe = scratch / 'probe'
    probe.mkdir()
    shutil.copy2(ROOT / 'probe/Probe.csproj', probe)
    code = HERE / 'MenuJourney.cs' if args.mode == 'menu' else ROOT / 'probe/Probe.cs'
    shutil.copy2(code, probe)
    report['driver'] = sha(probe / code.name)
    dotnet('driverBuild', 'build', 'probe/Probe.csproj', *common, *restore)
    if args.mode == 'menu':
        (game / '.silkzh-journey').touch()
    with exclusive_runtime():
        restart = args.mode == 'menu' and args.players == 5
        if restart:
            first = proof / 'first-launch'
            first.mkdir()
            report['firstLaunch'] = {}
            drive(args, game, first, report['firstLaunch'])
            check_idle()
            (game / '.silkzh-journey').write_text('restart', encoding='utf-8')
        drive(args, game, proof, report, restart)
    if args.keep_plugin:
        # Keep only our own tested plugin in this run's local, ignored evidence directory.
        if sha(dll) != report['dll'] or sha(target) != report['dll']:
            raise RuntimeError('Plugin changed during verification')
        shutil.copy2(dll, proof / 'SSMP.dll')
        if sha(proof / 'SSMP.dll') != report['dll']:
            raise RuntimeError('Retained plugin differs from tested plugin')


def drive(args, game, proof, report, restart=False):
    before = save_state()
    exe = game / (GAME + '.exe')
    command = [str(exe), '-batchmode', '-force-d3d11', '-nosound', '-logFile', 'runtime.log']
    report['command'] = command
    try:
        with subprocess.Popen(command, cwd=game) as process:
            report['pid'] = process.pid
            try:
                report['exit'] = process.wait(timeout=300)
            finally:
                if process.poll() is None:
                    process.kill()
                    process.wait()
    finally:
        report['savesUnchanged'] = before == save_state()
        for name in ('BepInEx/LogOutput.log', 'runtime.log', 'probe-results.txt', 'menu-journey.txt',
                     'native-title.png', 'multiplayer.png', 'host.png', 'party-view.png', 'room-rules.png',
                     'dps-sample.png', 'party-sample.png', 'waiting-room-3.png', 'waiting-room-full.png', 'outfit-sample.png'):
            if (game / name).exists():
                # Keep LocalMenuTest for a restart, never the preceding run's evidence.
                shutil.move(game / name, proof / Path(name).name)
    if not report['savesUnchanged'] or report['exit']:
        raise RuntimeError('Check the game exit code, save comparison and logs')
    log = (proof / 'LogOutput.log').read_text(encoding='utf-8-sig')
    for marker in ('Plugin SSMP (silkbound.ssmp) has loaded!', 'Loading [BossRule 0.3.40]'):
        if marker not in log:
            raise RuntimeError(f'Missing loader evidence: {marker}')
    pictures = ('native-title', 'multiplayer', 'host', 'party-view', 'room-rules',
                'waiting-room-3', 'waiting-room-full') if args.mode == 'menu' else ('dps-sample', 'outfit-sample', 'party-sample')
    for picture in pictures:
        screenshot = proof / f'{picture}.png'
        if not screenshot.is_file() or screenshot.stat().st_size < 1024:
            raise RuntimeError(f'Missing screenshot: {screenshot.name}')
    if args.mode == 'menu':
        events = (proof / 'menu-journey.txt').read_text(encoding='utf-8-sig').splitlines()
        pages = ['Multiplayer', 'Party View', 'Multiplayer', 'Party View', 'Multiplayer', 'Host a Game', 'Room Rules', 'Host a Game',
                 'Multiplayer', 'Join a Game', 'Join by IP', 'Join a Game', 'Multiplayer']
        expected = [f'READY StartMultiplayerButton players={args.players}']
        effect_checks = iter(('PASS Party Effects full and no retired controls', 'PASS Party Effects reopened'))
        for page in pages:
            expected.extend(['ACTION submit ', f'VIEW {page} -> '])
            if page == 'Party View':
                expected.append(next(effect_checks))
            if page == 'Room Rules' and args.players == 5:
                expected.append('PASS preset B after restart then A' if restart else 'PASS preset A to B')
        expected.extend([
            'MMS offline responses=',
            'PASS automatic outfit note and navigation',
            'VIEW Waiting Room fixture -> 3 players',
            f'VIEW Waiting Room fixture -> {args.players} players',
            'PASS menu-navigation'
        ])
        if len(events) != len(expected) or not all(line.startswith(prefix) if prefix.endswith((' ', '='))
                                                  else line == prefix for line, prefix in zip(events, expected)):
            raise RuntimeError('Incomplete menu evidence: check menu-journey.txt')
        settings = json.loads((game / 'LocalMenuTest/modsettings.json').read_text(encoding='utf-8-sig'))
        report['dressColor'] = settings.get('DressColor')
        if report['dressColor'] != 0:
            raise RuntimeError('Menu changed the legacy colour preference')
        report['partyEffects'] = settings.get('PartyEffects')
        if report['partyEffects'] != 1:
            raise RuntimeError('Full party effects were not saved')
        report['partyBossHide'] = settings.get('PartyBossHide')
        if report['partyBossHide'] is not True:
            raise RuntimeError('Boss fight peer hiding was not kept')
        five = args.players == 5
        rules = settings['FivePlayerRules' if five else 'ServerSettings']
        preset = ('A' if restart else 'B') if five else 'classic'
        expected_rules = dict(BossHealthFixed=0, BossHealthPerPlayer=75 if preset == 'A' else 50,
                              RebindsPerFight=2 if five else 1, RebindEnabled=True, DoubleMobHealth=False,
                              RallyAtBoss=preset != 'B', BossWaitRule=preset != 'B', AlwaysShowMapIcons=True,
                              ConfirmRally=False, DynamicDifficulty=False, KeepLadders=True)
        for key, value in expected_rules.items():
            if rules.get(key) != value:
                raise RuntimeError(f'Incorrect saved {preset} rule {key}: {rules.get(key)}')
        report['preset'] = preset
    else:
        checks = (proof / 'probe-results.txt').read_text(encoding='utf-8-sig').splitlines()
        if not checks or checks[-1] != 'ALL PROBES PASSED' or any(s.startswith('FAIL ') for s in checks):
            raise RuntimeError('Probe failed or incomplete: check probe-results.txt')
        for marker in ('PASS isolated configuration', 'PASS GameStyleMenu', f'PASS room roster {args.players}',
                       'PASS optional boss scaling hook', 'PASS temporary step hook', 'PASS timed passage hook',
                       'PASS rendered geometry Self Arrow', 'PASS native quick map hook',
                       'PASS map usernames above peer icons', 'PASS retired party overlays absent', 'PASS remove guide',
                       'PASS party status notice roundtrip', 'PASS party signal notice roundtrip',
                       'PASS rescue prompt', 'PASS rebind reach widened',
                       'PASS rebind ground and revive state hooks',
                       'PASS rebind revive decision captured before release',
                       'PASS rebind revive decision survives released state', 'PASS room rule updates apply without chat',
                       f'PASS isolated host profile {args.players}P', f'PASS addon compatibility 3.1-{args.players}',
                       *(('PASS Boss HP default x4', 'PASS Boss HP scheme B x3') if args.players == 5
                         else ('PASS Boss HP default x2.5',)),
                       'PASS boss invitation sequence and rank', 'PASS party rules network roundtrip',
                       'PASS scheme A five-player defaults' if args.players == 5 else 'PASS classic 4P defaults',
                       'PASS boss DPS start hook', 'PASS boss DPS outcome hook', 'PASS boss DPS begin roundtrip',
                       'PASS boss DPS report roundtrip', 'PASS boss DPS result roundtrip', 'PASS boss DPS body matching',
                       'PASS boss DPS settlement lines', 'PASS boss DPS panel layout',
                       'PASS boss DPS queued finals', 'PASS boss DPS full roster wipe',
                       'PASS boss fight hides peer figure and keeps overhead name',
                       'PASS boss hide follows local switch', 'PASS boss finish restores peer figure',
                       'PASS local double jump spawn hook', 'PASS five pooled wing designs',
                       'PASS outfit login roundtrip', 'PASS reliable outfit arrival roundtrip',
                       'PASS assigned outfit in waiting room', 'PASS pooled mask reassigned',
                       'PASS independent masks on shared atlas', 'PASS restore original face and renderer',
                       *(f'PASS unique mask {i} {name}' for i, name in enumerate(('霜冠', '绯印', '青藤', '流焰', '星月'), 248))):
            if marker not in checks:
                raise RuntimeError(f'Missing probe evidence: {marker}')
        if any(s.startswith('NOTE wing probe uses the loaded double jump prefab ') for s in checks) and 'PASS restore vanilla wings' in checks:
            report['wingSource'] = 'prefab'
        elif any(s.startswith('NOTE wing probe uses a synthetic particle fixture.') for s in checks) and 'PASS restore fixture wing material' in checks:
            report['wingSource'] = 'fixture'
        else:
            raise RuntimeError('Missing or inconsistent wing material restoration evidence')
        report['probeChecks'] = sum(s.startswith('PASS ') for s in checks)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--game', type=Path, default=STEAM)
    parser.add_argument('--runtime', type=Path, default=RUNTIME)
    parser.add_argument('--players', type=int, choices=(4, 5), default=5)
    parser.add_argument('--mode', choices=('menu', 'probe'), default='menu')
    parser.add_argument('--keep-plugin', action='store_true', help='Keep the verified SSMP.dll in the local evidence directory')
    parser.add_argument('--doctor', action='store_true')
    args = parser.parse_args()
    args.game = args.game.resolve()
    args.runtime = args.runtime.resolve()
    report = doctor(args)
    print(json.dumps(report, indent=2), flush=True)
    if args.doctor:
        return
    run_id = time.strftime('%Y%m%d-%H%M%S') + f'-{args.mode}-{args.players}p-' + uuid.uuid4().hex[:6]
    proof = ROOT / 'artifacts/verify' / run_id
    proof.mkdir(parents=True)
    print(f'Evidence: {proof}', flush=True)
    report['passed'] = False
    scratch = None
    try:
        with tempfile.TemporaryDirectory(prefix='silkzh-') as tmp:
            scratch = Path(tmp)
            run(args, proof, scratch, report)
        report['passed'] = True
    except Exception as exc:
        report['error'] = str(exc)
        raise
    finally:
        report['cleaned'] = scratch is not None and not scratch.exists()
        (proof / 'result.json').write_text(json.dumps(report, indent=2), encoding='utf-8')
    print(f"PASS {args.mode} {args.players}P, {report['tests']['passed']} tests, cleaned={report['cleaned']}")


if __name__ == '__main__':
    main()
