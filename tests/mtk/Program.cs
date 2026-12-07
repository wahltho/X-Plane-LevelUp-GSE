using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Diagnostics;
using LevelUp.NavTableUpdater.Core.Aircraft;
using LevelUp.NavTableUpdater.Core.Content;
using LevelUp.NavTableUpdater.Core.State;
var package=Path.GetFullPath(args[0]);
var temp=Path.Combine(Path.GetTempPath(),"gse-mtk-"+Guid.NewGuid());
Directory.CreateDirectory(temp);
try {
 var aircraft=Path.Combine(temp,"aircraft");Directory.CreateDirectory(aircraft);
 var name=Environment.GetEnvironmentVariable("GSE_TEST_VARIANT")??"737_70NG";
 var acf=Path.Combine(aircraft,name+".acf");
 var reference=Environment.GetEnvironmentVariable("GSE_TEST_AIRCRAFT_REF");
 if(reference is null)File.WriteAllText(acf,"1200 Version\n");
 else {
  foreach(var file in Directory.GetFiles(reference,"*",SearchOption.AllDirectories)) {
   var target=Path.Combine(aircraft,Path.GetRelativePath(reference,file));
   Directory.CreateDirectory(Path.GetDirectoryName(target)!);File.Copy(file,target);
  }
 }
 var variant=new AircraftVariantViewAnalysis("levelup-737-700","LevelUp 737-700","LevelUp",acf,Path.ChangeExtension(acf,null)+"_prefs.txt","test","test","V2.S1.51","V2.S1.51",null,null,null,null,0,0,null,null,null,null,"test","test","test","test");
 var store=new ToolStateStore(Path.Combine(temp,"state"),Path.Combine(temp,"backups"));
 var catalogPath=Environment.GetEnvironmentVariable("GSE_TEST_CATALOG")??throw new Exception("Supply the ownership catalog explicitly");
 var published=ContentPackageCatalog.Parse(File.ReadAllText(catalogPath));
 // The unreleased local payload must still be rejected by the production source gate.
 var qualified=new CompatibilityPackageOperation(store,()=>false,()=>published);
 var denied=await qualified.RunAsync(ContentPatchAction.Install,variant,package,["gse"]);
 if(denied.Succeeded||denied.Changed)throw new Exception("Unreleased local payload passed the catalog gate");
 Console.WriteLine("Production catalog correctly blocks unreleased local package: "+denied.Message);
 // Same explicit schema-2 lifecycle fixture as MTK's OwnershipTestCatalog.
 // This exercises planner/engine/ownership/backup behavior, not release qualification.
 var fixtureOptions=new JsonSerializerOptions{PropertyNamingPolicy=JsonNamingPolicy.CamelCase,Converters={new JsonStringEnumConverter(JsonNamingPolicy.CamelCase)}};
 var fixture=new ContentPackageCatalogDocument {
  SchemaVersion=2,CatalogVersion=published.CatalogVersion,MinimumToolkitVersion=published.MinimumToolkitVersion,
  Packages=published.Packages.ToList(),OwnershipPolicies=published.OwnershipPolicies.ToList()
 };
 // A schema-2 group expects sources for every member; bind the cached historical
 // group's actual source membership. Ownership policies/targets remain unchanged.
 foreach(var other in JsonSerializer.Deserialize<string[]>(Environment.GetEnvironmentVariable("GSE_TEST_OTHER_PACKAGES")??"[]")!) {
  var manifest=CompatibilityPackageLoader.LoadDirectory(other).Manifest;
  var entry=fixture.Packages.SingleOrDefault(p=>p.PackageId==manifest.PackageId);
  if(entry?.Distribution.Kind==ContentPackageDistributionKind.CatalogGroup)
   entry.Members.RemoveAll(m=>!manifest.Sources.Any(source=>source.ModuleId==m.ModuleId&&source.PackageId==m.PackageId));
 }
 var catalog=ContentPackageCatalog.Parse(JsonSerializer.Serialize(fixture,fixtureOptions));
 var op=new CompatibilityPackageOperation(store,()=>false,()=>catalog);
 void Runtime() {
  var jit=Environment.GetEnvironmentVariable("GSE_TEST_LUAJIT");if(jit is null)return;
  var source=Environment.GetEnvironmentVariable("GSE_TEST_SOURCE")!;
  var info=new ProcessStartInfo(jit){RedirectStandardOutput=true,RedirectStandardError=true};
  foreach(var arg in new[]{Path.Combine(source,"tests/lifecycle.lua"),source,aircraft,Environment.GetEnvironmentVariable("GSE_TEST_XPLANE_ROOT")!,Path.Combine(reference!,"plugins/xlua/init.lua"),Path.Combine(aircraft,"plugins/xlua/scripts/LU_737NG.GSE"),Path.Combine(aircraft,"objects/LU_GSE_stairs"),name+".acf"})info.ArgumentList.Add(arg);
  using var process=Process.Start(info)!;var output=process.StandardOutput.ReadToEnd()+process.StandardError.ReadToEnd();process.WaitForExit();
  if(process.ExitCode!=0)throw new Exception("Installed runtime: "+output);
  Console.WriteLine("Installed runtime "+name+": "+output.Trim());
 }
 var otherPackages=JsonSerializer.Deserialize<string[]>(Environment.GetEnvironmentVariable("GSE_TEST_OTHER_PACKAGES")??"[]")!;
 foreach(var other in otherPackages) {
  var otherLoaded=CompatibilityPackageLoader.LoadDirectory(other);
  var applied=await op.RunAsync(ContentPatchAction.Install,variant,other,otherLoaded.Manifest.Modules.Select(m=>m.ModuleId).Where(id=>id!="gse").ToArray());
  if(!applied.Succeeded)throw new Exception("Other patch: "+applied.Message);
 }
 // Deliberate user edits after the other patches; GSE never owns these bytes.
 File.AppendAllText(acf,"\n# retained user configuration\n");
 var user=Path.Combine(aircraft,"user-customization.txt");File.WriteAllText(user,"retain me");
 var protectedBytes=Directory.GetFiles(aircraft,"*",SearchOption.AllDirectories).ToDictionary(p=>p,p=>SHA256.HashData(File.ReadAllBytes(p)));
 var otherState=(store.TryGetContentInstallation(aircraft)?.ContentComponents??[]).Where(p=>p.Key!="jt8d17.levelup-737ng.gse").ToDictionary(p=>p.Key,p=>JsonSerializer.Serialize(p.Value));
 var otherBackups=Directory.Exists(store.BackupRootPath)?Directory.GetFiles(store.BackupRootPath,"*",SearchOption.AllDirectories).ToDictionary(p=>p,p=>SHA256.HashData(File.ReadAllBytes(p))):new Dictionary<string,byte[]>();
 void AssertProtected() {
  foreach(var entry in protectedBytes)if(!File.Exists(entry.Key)||!SHA256.HashData(File.ReadAllBytes(entry.Key)).SequenceEqual(entry.Value))throw new Exception("Other patch/user file changed: "+entry.Key);
  foreach(var entry in otherBackups)if(!File.Exists(entry.Key)||!SHA256.HashData(File.ReadAllBytes(entry.Key)).SequenceEqual(entry.Value))throw new Exception("Other backup changed: "+entry.Key);
  var current=(store.TryGetContentInstallation(aircraft)?.ContentComponents??[]).Where(p=>p.Key!="jt8d17.levelup-737ng.gse").ToDictionary(p=>p.Key,p=>JsonSerializer.Serialize(p.Value));
  if(current.Count!=otherState.Count||otherState.Any(p=>!current.TryGetValue(p.Key,out var value)||value!=p.Value))throw new Exception("Other ownership/restore history changed");
 }
 var loaded=CompatibilityPackageLoader.LoadDirectory(package);
 if(loaded.Manifest.SchemaVersion!=4)throw new Exception("Wrong schema");
 var result=await op.RunAsync(ContentPatchAction.Install,variant,package,["gse"]);
 if(!result.Succeeded)throw new Exception(result.Message);
 result=await op.RunAsync(ContentPatchAction.Update,variant,package,["gse"]);
 if(!result.Succeeded||result.Changed)throw new Exception("Repeat was not idempotent: "+result.Message);
 Runtime();AssertProtected();
 result=await op.RunAsync(ContentPatchAction.Repair,variant,package,["gse"]);
 if(!result.Succeeded)throw new Exception("Repair: "+result.Message);
 Runtime();AssertProtected();
 var marker=Path.Combine(aircraft,"plugins/xlua/scripts/LU_737NG.GSE/.standalone-owner");File.WriteAllText(marker,"foreign owner");
 result=await op.RunAsync(ContentPatchAction.Repair,variant,package,["gse"]);
 if(result.Succeeded)throw new Exception("Foreign ownership marker was ignored");File.Delete(marker);
 AssertProtected();
 var restored=op.Restore(variant,package);if(!restored.Succeeded)throw new Exception(restored.Message);
 AssertProtected();
 foreach(var path in new[]{"objects/GSE","objects/LU_GSE_stairs","plugins/xlua/scripts/LU_737NG.GSE"})
  if(Directory.Exists(Path.Combine(aircraft,path)))throw new Exception("Fresh scope survived restore: "+path);
 if(args.Length>1) {
  var native=Path.Combine(aircraft,"objects/GSE/gpu.obj");Directory.CreateDirectory(Path.GetDirectoryName(native)!);
  var original=File.ReadAllBytes(args[1]);File.WriteAllBytes(native,original);
  result=await op.RunAsync(ContentPatchAction.Install,variant,package,["gse"]);
  if(!result.Succeeded||File.Exists(native))throw new Exception("Native retirement failed: "+result.Message);
  restored=op.Restore(variant,package);
  if(!restored.Succeeded||!File.ReadAllBytes(native).SequenceEqual(original))throw new Exception("Native byte-identical restore failed");
 }
 foreach(var previous in args.Skip(2)) {
  result=await op.RunAsync(ContentPatchAction.Install,variant,Path.GetFullPath(previous),["gse"]);
  if(!result.Succeeded)throw new Exception("Previous install: "+result.Message);
  result=await op.RunAsync(ContentPatchAction.Update,variant,package,["gse"]);
  if(!result.Succeeded)throw new Exception("Upgrade: "+result.Message);
  foreach(var file in Directory.GetFiles(Path.Combine(package,"modules/gse"),"*",SearchOption.AllDirectories)) {
   var relative=Path.GetRelativePath(Path.Combine(package,"modules/gse"),file);
   if(!File.ReadAllBytes(file).SequenceEqual(File.ReadAllBytes(Path.Combine(aircraft,relative))))throw new Exception("Upgrade payload mismatch: "+relative);
  }
  result=await op.RunAsync(ContentPatchAction.Update,variant,package,["gse"]);
  if(!result.Succeeded||result.Changed)throw new Exception("Upgrade repeat failed");
  Runtime();AssertProtected();
  restored=op.Restore(variant,package);
  if(!restored.Succeeded)throw new Exception("Upgrade restore: "+restored.Message);
  if(args.Length>1&&!File.ReadAllBytes(Path.Combine(aircraft,"objects/GSE/gpu.obj")).SequenceEqual(File.ReadAllBytes(args[1])))throw new Exception("Upgrade lost native original");
  AssertProtected();
  Console.WriteLine("MTK previous ZIP upgrade/repeat/payload/restore PASS: "+previous);
 }
 var originals=Environment.GetEnvironmentVariable("GSE_TEST_ORIGINAL_GSE");
 if(originals is not null) {
  var scope=Path.Combine(aircraft,"objects/GSE");
  if(Directory.Exists(scope))Directory.Delete(scope,true);
  Directory.CreateDirectory(scope);
  var originalsByName=Directory.GetFiles(originals).ToDictionary(p=>Path.GetFileName(p)!,p=>File.ReadAllBytes(p));
  foreach(var entry in originalsByName)File.WriteAllBytes(Path.Combine(scope,entry.Key!),entry.Value);
  result=await op.RunAsync(ContentPatchAction.Install,variant,package,["gse"]);
  if(!result.Succeeded)throw new Exception("Complete original scope: "+result.Message);
  result=await op.RunAsync(ContentPatchAction.Update,variant,package,["gse"]);
  if(!result.Succeeded||result.Changed)throw new Exception("Complete scope repeat failed");
  restored=op.Restore(variant,package);
  if(!restored.Succeeded)throw new Exception("Complete scope restore: "+restored.Message);
  if(Directory.GetFiles(scope).Length!=originalsByName.Count)throw new Exception("Original scope count changed");
  foreach(var entry in originalsByName)
   if(!File.ReadAllBytes(Path.Combine(scope,entry.Key!)).SequenceEqual(entry.Value))throw new Exception("Original scope bytes changed: "+entry.Key);
  var changed=Path.Combine(scope,"gpu.obj");File.AppendAllText(changed,"modified");
  var bad=File.ReadAllBytes(changed);
  result=await op.RunAsync(ContentPatchAction.Install,variant,package,["gse"]);
  if(result.Succeeded||!File.ReadAllBytes(changed).SequenceEqual(bad))throw new Exception("Modified original accepted or changed");
  Console.WriteLine("MTK complete original GSE scope install/repeat/restore and changed-original rejection PASS: "+originals);
 }
 AssertProtected();
 Console.WriteLine("MTK other-patch files, ownership, backups and user edits preserved PASS: "+string.Join(",",otherPackages));
 Console.WriteLine("MTK actual package: schema4 load/install/repeat/foreign-owner blocking/restore passed.");
} finally {Directory.Delete(temp,true);}
