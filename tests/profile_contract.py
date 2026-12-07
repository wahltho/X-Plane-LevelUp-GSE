"""Accept unrelated ACF edits; reject changed geometry and mixed release OBJ pairs using actual release fixtures."""
import argparse,importlib.util,json,shutil,subprocess,tempfile,zipfile,sys
from pathlib import Path
ROOT=Path(__file__).resolve().parents[1]
p=argparse.ArgumentParser()
for n in ('zip','reference','other-reference','luajit','xlua-init','xplane-root'):p.add_argument('--'+n,required=True,type=Path)
a=p.parse_args()
with tempfile.TemporaryDirectory() as t:
 base=Path(t).resolve();pkg=base/'package'
 with zipfile.ZipFile(a.zip) as z:z.extractall(pkg)
 sys.path.insert(0,str(pkg))
 spec=importlib.util.spec_from_file_location('installer',pkg/'z_Install.py');installer=importlib.util.module_from_spec(spec);spec.loader.exec_module(installer)
 data=json.loads((pkg/'profiles.json').read_text())
 for name,legacy in data['variants'].items():
  root=base/name;root.mkdir();(root/'plugins/xlua/scripts').mkdir(parents=True)
  obj=root/legacy['door_object']['path'];obj.parent.mkdir(parents=True)
  shutil.copy2(a.reference/name,root/name);shutil.copy2(a.reference/legacy['door_object']['path'],obj)
  installer.run('check',root,pkg)
  # A known compatible mesh remains valid across releases; no full-ACF hash gate.
  original_acf=(root/name).read_bytes();shutil.copy2(a.other_reference/name,root/name)
  installer.run('check',root,pkg)
  r=subprocess.run([str(a.luajit),str(ROOT/'tests/lifecycle.lua'),str(ROOT),str(root),str(a.xplane_root),str(a.xlua_init),str(pkg/'modules/gse/plugins/xlua/scripts/LU_737NG.GSE'),str(pkg/'modules/gse/objects/LU_GSE_stairs'),name],capture_output=True,text=True)
  assert r.returncode==0,r.stdout+r.stderr
  (root/name).write_bytes(original_acf)
  print(name,'known compatible cross-release ACF/mesh accepted PASS',flush=True)
  for case in ('changed-geometry','changed-obj'):
   if case=='changed-geometry':
    original=(root/name).read_bytes();(root/name).write_bytes(original+b'\nP acf/_board_1/0 900\n')
   else:
    original=obj.read_bytes();obj.write_bytes(original+b'\n# modified door mesh\n')
   try:installer.run('install',root,pkg)
   except installer.InstallError:pass
   else:raise AssertionError('Unsupported fixture installed')
   assert not (root/installer.STATE).exists()
   r=subprocess.run([str(a.luajit),str(ROOT/'tests/lifecycle.lua'),str(ROOT),str(root),str(a.xplane_root),str(a.xlua_init),str(pkg/'modules/gse/plugins/xlua/scripts/LU_737NG.GSE'),str(pkg/'modules/gse/objects/LU_GSE_stairs'),name,'reject'],capture_output=True,text=True)
   assert r.returncode==0,r.stdout+r.stderr
   (root/name if case=='changed-geometry' else obj).write_bytes(original)
   print(name,case,'installer rejects without writes; runtime suppresses PASS',flush=True)
