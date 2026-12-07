"""Geometry is identity; unrelated ACF edits must survive every GSE operation."""
import copy, importlib.util, json, unittest
from pathlib import Path
ROOT=Path(__file__).resolve().parents[1]
spec=importlib.util.spec_from_file_location('gse_installer_geometry',ROOT/'z_Install.py')
installer=importlib.util.module_from_spec(spec);spec.loader.exec_module(installer)

class GeometryContractTests(unittest.TestCase):
 def test_all_reference_profiles_and_independent_changes(self):
  profiles=json.loads((ROOT/'packaging/aircraft_profiles.json').read_text())
  count=0
  for name,candidates in profiles.items():
   for p in candidates:
    count+=1
    with self.subTest(name=name,release=p['release']):
     values={k:str(v) for k,v in (p['signature']|p['object_signature']).items()}
     values['_obja/count']='98'
     values.update({'acf/_cgY':str(p['cg'][1]/.3048),'acf/_cgZ':str(p['cg'][2]/.3048)})
     def match(v,dupes=()):return installer.acf_geometry_matches((v,set(dupes)),p)
     self.assertTrue(match(values))
     benign=values|{'acf/_tailnum':'CUSTOM','acf/_m_fuel_tot':'12345','acf/_cgZ':'90.25'}
     self.assertTrue(match(benign))
     prefix=next(k.rsplit('/',1)[0] for k in p['object_signature'])
     moved={('_obja/97'+k[len(prefix):] if k.startswith(prefix+'/') else k):v for k,v in benign.items()}
     self.assertTrue(match(moved))
     self.assertFalse(match(moved|{'_obja/count':'97'}))
     self.assertFalse(match(values,['_obja/count']))
     for bad in ('nan','inf','-1','0','2.5'):
      self.assertFalse(match(values|{'_obja/count':bad}))
     harmless=values|{'acf/_unrelated':p['door_object']['path'][8:]}
     self.assertTrue(match(harmless,['acf/_unrelated']))
     for key in p['signature']:
      self.assertFalse(match(values|{key:str(float(values[key])+1)}),key)
      self.assertFalse(match(values,[key]),key)
     for key in p['object_signature']:
      bad=values.copy();del bad[key];self.assertFalse(match(bad),key)
      self.assertFalse(match(values,[key]),key)
     self.assertFalse(match(values|{prefix+'/_v10_att_x_acf_prt_ref':'1'}))
     duplicate=values|{k.replace(prefix,'_obja/97',1):v for k,v in p['object_signature'].items()}
     self.assertFalse(match(duplicate))
     for key in ('acf/_cgY','acf/_cgZ'):
      for bad in ('nan','inf','-inf','1000000000','invalid'):
       self.assertFalse(match(values|{key:bad}))
      self.assertFalse(match(values,[key]))
      bad=values.copy();del bad[key];self.assertFalse(match(bad))
  self.assertEqual(count,15)

if __name__=='__main__':unittest.main()
