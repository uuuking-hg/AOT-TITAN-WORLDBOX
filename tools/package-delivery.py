"""Package an accepted 0.9.1 installation and verify every archived byte.

Does not create or rewrite acceptance claims. The final verification document
must already have been authored after the main agent's actual checks.
"""
from pathlib import Path
from datetime import datetime
import hashlib
import json
import shutil
import zipfile

root = Path(__file__).resolve().parent.parent
source = root / 'src/AOT_TITAN_GRAPPLE'
installed = Path(r'E:\OWL\gameversion\worldbox-904015500c9d\mods\AOT_TITAN_GRAPPLE')
artifacts = root / 'artifacts'
allowed_roots = {'Code', 'GameResources', 'mod.json', 'settings.json'}
version = json.loads((source / 'mod.json').read_text(encoding='utf-8-sig'))['version']


def require(condition, message):
    if not condition:
        raise RuntimeError(message)


def sha(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def read(path):
    return path.read_text(encoding='utf-8-sig', errors='replace')


def check_report(path, minimum, label):
    lines = read(path).splitlines()
    passed = sum(line.startswith('PASS ') for line in lines)
    failed = sum(line.startswith('FAIL ') for line in lines)
    require(passed >= minimum and failed == 0,
            f'{label}: required >= {minimum} PASS and 0 FAIL, got {passed} PASS / {failed} FAIL')
    return passed, failed


require(version == '0.9.1', f'This delivery gate is for 0.9.1, not {version}')
verification = artifacts / f'verification-{version}.md'
require(verification.is_file() and len(read(verification).strip()) > 100,
        f'Missing completed acceptance record: {verification}')
require(version in read(verification), 'Acceptance record does not identify this version')
require((root / 'README.md').is_file(), 'README.md is missing')

# Capture immutable evidence first. Validate the copies that will be packaged,
# rather than one version of Player.log and then archiving a later version.
artifacts.mkdir(parents=True, exist_ok=True)
reports = {}
for name in ('startup-report', 'self-test-report', 'campaign-checks-report', 'building-checks-report', 'runtime-status'):
    origin = installed / f'{name}.txt'
    require(origin.is_file(), f'Missing installed evidence: {origin}')
    destination = artifacts / f'{name}-{version}.txt'
    shutil.copy2(origin, destination)
    reports[name] = destination
final_log = artifacts / f'gameplay-final-{version}.log'
shutil.copy2(Path(r'C:\Users\uuu\AppData\LocalLow\mkarpenko\WorldBox\Player.log'), final_log)

passed, failed = check_report(reports['self-test-report'], 164, 'Legacy entity checks')
campaign_passed, campaign_failed = check_report(reports['campaign-checks-report'], 16, 'Campaign entity checks')
building_passed, building_failed = check_report(reports['building-checks-report'], 8, 'Native building checks')
require(f'AOT {version} startup ' in read(reports['startup-report']), 'Startup evidence version mismatch')
log_text = read(final_log)
ready = f'AOT_READY v{version}'
require(ready in log_text, 'Final log has no matching ready marker')
session = log_text[log_text.rfind(ready):]
require('AOT_SELF_TEST PASS' in session, 'Latest mod startup has no legacy self-test PASS')
require('AOT_CAMPAIGN_CHECKS PASS' in session, 'Latest mod startup has no campaign checks PASS')
require('AOT_BUILDING_CHECKS PASS' in session, 'Latest mod startup has no native building checks PASS')
require('AOT runtime:' not in log_text, 'Final log contains an AOT runtime error')
require('AOT_SELF_TEST FAIL' not in session and 'AOT_CAMPAIGN_CHECKS FAIL' not in session,
        'Latest mod startup includes failed checks')
require('Campaign ' in read(reports['runtime-status']), 'Final runtime snapshot has no active campaign')

files = sorted(path for path in source.rglob('*') if path.is_file())
require(bool(files), 'Source tree is empty')
source_paths = {path.relative_to(source).as_posix() for path in files}
installed_paths = {
    path.relative_to(installed).as_posix()
    for path in installed.rglob('*')
    if path.is_file() and path.relative_to(installed).parts[0] in allowed_roots
}
require(source_paths == installed_paths,
        'Installed source/resource set differs: missing=' + str(sorted(source_paths-installed_paths)) +
        ' extra=' + str(sorted(installed_paths-source_paths)))
entries = []
members = {}
for path in files:
    relative = path.relative_to(source)
    require(relative.parts[0] in allowed_roots, f'Unexpected source package file: {relative}')
    digest = sha(path)
    target = installed / relative
    require(target.is_file() and digest == sha(target), f'Installed hash mismatch: {relative}')
    entries.append({'path': relative.as_posix(), 'sha256': digest})
    members['AOT_TITAN_GRAPPLE/' + relative.as_posix()] = (path, digest)

evidence = list(reports.values()) + [final_log, verification]
members['AOT_TITAN_GRAPPLE/README.md'] = (root / 'README.md', sha(root / 'README.md'))
members[f'AOT_TITAN_GRAPPLE/verification-{version}.md'] = (verification, sha(verification))
for path in evidence:
    if path == verification:
        continue
    members['AOT_TITAN_GRAPPLE/evidence/' + path.name] = (path, sha(path))

package = artifacts / f'AOT_TITAN_GRAPPLE-{version}.zip'
temporary = artifacts / (package.name + '.tmp')
with zipfile.ZipFile(temporary, 'w', zipfile.ZIP_DEFLATED) as archive:
    for member, (path, digest) in members.items():
        archive.write(path, member)
with zipfile.ZipFile(temporary) as archive:
    names = archive.namelist()
    require(archive.testzip() is None, 'ZIP CRC verification failed')
    require(len(names) == len(set(names)) == len(members), 'Duplicate or missing ZIP members')
    require(set(names) == set(members), 'Unexpected ZIP member names')
    for member, (path, digest) in members.items():
        require(hashlib.sha256(archive.read(member)).hexdigest() == digest,
                f'ZIP member hash mismatch: {member}')
temporary.replace(package)

manifest = {
    'version': version,
    'packaged_at': datetime.now().astimezone().isoformat(),
    'source_files': len(files),
    'installed_hash_match': True,
    'installed_file_set_match': True,
    'entity_checks_passed': passed,
    'entity_checks_failed': failed,
    'campaign_checks_passed': campaign_passed,
    'campaign_checks_failed': campaign_failed,
    'native_building_checks_passed': building_passed,
    'native_building_checks_failed': building_failed,
    'zip_entries': len(members),
    'zip_sha256': sha(package),
    'zip_crc_verified': True,
    'all_zip_member_hashes_verified': True,
    'files': entries,
    'packaged_members': {member: digest for member, (path, digest) in members.items()},
    'evidence': {path.name: sha(path) for path in evidence},
}
serialized = json.dumps(manifest, indent=2, ensure_ascii=False)
(artifacts / f'delivery-manifest-{version}.json').write_text(serialized, encoding='utf-8')
(artifacts / 'delivery-manifest.json').write_text(serialized, encoding='utf-8')
print(f'{version}: {len(files)} source/install hashes match; legacy {passed} PASS / {failed} FAIL; '
      f'campaign {campaign_passed} PASS / {campaign_failed} FAIL; {len(members)} ZIP entries verified.')
print(package)
