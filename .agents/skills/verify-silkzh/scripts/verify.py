"""Build a clean SilkZH snapshot and exercise it in a disposable Windows runtime."""
import argparse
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


def check_idle():
    result = subprocess.run(['tasklist.exe', '/FI', f'IMAGENAME eq {GAME}.exe', '/FO', 'CSV', '/NH'],
                            check=True, stdout=subprocess.PIPE)
    if (GAME + '.exe').lower().encode() in result.stdout.lower():
        raise RuntimeError('A game is already running. Leave it alone and retry after it exits.')


def doctor(args):
    check_idle()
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
    check_idle()
    before = save_state()
    exe = game / (GAME + '.exe')
    command = [str(exe), '-batchmode', '-force-d3d11', '-nosound', '-logFile', 'runtime.log']
    report['command'] = command
    try:
        with subprocess.Popen(command, cwd=game) as process:
            report['pid'] = process.pid
            try:
                report['exit'] = process.wait(timeout=100)
            finally:
                if process.poll() is None:
                    process.kill()
                    process.wait()
    finally:
        report['savesUnchanged'] = before == save_state()
        for name in ('BepInEx/LogOutput.log', 'runtime.log', 'probe-results.txt', 'menu-journey.txt'):
            if (game / name).exists():
                shutil.copy2(game / name, proof)
    if not report['savesUnchanged'] or report['exit']:
        raise RuntimeError('Check the game exit code, save comparison and logs')
    log = (proof / 'LogOutput.log').read_text(encoding='utf-8-sig')
    for marker in ('Plugin SSMP (silkbound.ssmp) has loaded!', 'Loading [BossRule 0.3.40]'):
        if marker not in log:
            raise RuntimeError(f'Missing loader evidence: {marker}')
    if args.mode == 'menu':
        events = (proof / 'menu-journey.txt').read_text(encoding='utf-8-sig').splitlines()
        pages = ['Multiplayer', 'Host a Game', 'Multiplayer', 'Join a Game', 'Join by IP', 'Join a Game', 'Multiplayer']
        expected = [f'READY StartMultiplayerButton players={args.players}']
        for page in pages:
            expected.extend(['ACTION submit ', f'VIEW {page} -> '])
        expected.extend(['MMS offline responses=', 'ACTION dress move right', 'VIEW Dress -> 橙色', 'PASS menu-navigation'])
        if len(events) != len(expected) or not all(line.startswith(prefix) for line, prefix in zip(events, expected)):
            raise RuntimeError('Incomplete menu evidence: check menu-journey.txt')
        settings = json.loads((game / 'LocalMenuTest/modsettings.json').read_text(encoding='utf-8-sig'))
        report['dressColor'] = settings.get('DressColor')
        if report['dressColor'] != 1:
            raise RuntimeError('Orange dress was not persisted')
    else:
        checks = (proof / 'probe-results.txt').read_text(encoding='utf-8-sig').splitlines()
        for marker in ('PASS isolated configuration', 'PASS GameStyleMenu', f'PASS room roster {args.players}', 'ALL PROBES PASSED'):
            if marker not in checks:
                raise RuntimeError(f'Missing probe evidence: {marker}')
        report['probeChecks'] = sum(s.startswith('PASS ') for s in checks)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--game', type=Path, default=STEAM)
    parser.add_argument('--runtime', type=Path, default=RUNTIME)
    parser.add_argument('--players', type=int, choices=(4, 5), default=5)
    parser.add_argument('--mode', choices=('menu', 'probe'), default='menu')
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
