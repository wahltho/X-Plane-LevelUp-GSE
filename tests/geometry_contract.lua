local root=assert(arg[1]);local G=dofile(root..'/runtime/geometry.lua');local P=dofile(root..'/runtime/profiles.lua')
local count=0
for name,candidates in pairs(P.aircraft_profiles) do
 for _,p in ipairs(candidates) do
  count=count+1
  local values={}
  for k,v in pairs(p.signature) do values[k]=tostring(v) end
  for k,v in pairs(p.object_signature) do values[k]=v end
  values['_obja/count']='98'
  values['acf/_cgY']=tostring(p.cg[2]/.3048);values['acf/_cgZ']=tostring(p.cg[3]/.3048)
  local function text(changes,drop)
   local lines={}
   for k,v in pairs(values) do if k~=drop then lines[#lines+1]='P '..k..' '..tostring(changes[k] or v) end end
   return table.concat(lines,'\r\n')..'\n'
  end
  assert(G.validate_acf(text({}),p),name)
  for _,key in ipairs({'acf/_cgY','acf/_board_1/0','_obja/count'}) do
   for _,rest in ipairs({'','0 extra'}) do assert(not G.validate_acf(text({})..'P '..key..' '..rest..'\n',p),'malformed duplicate '..key) end
  end
  local benign=text({['acf/_cgZ']='90.25'})..'P acf/_tailnum CUSTOM\nI 0 gen_rotary CPDLC PATCH ATC MSG\n'
  local cg=assert(G.validate_acf(benign,p));assert(math.abs(cg[3]-90.25*.3048)<1e-6)
  local prefix=next(p.object_signature):match('^(.*)/[^/]+$')
  local moved=benign:gsub(prefix:gsub('([^%w])','%%%1')..'/','_obja/97/')
  assert(G.validate_acf(moved,p),'reindexed fuselage')
  assert(not G.validate_acf(moved:gsub('P _obja/count 98','P _obja/count 97'),p),'inactive attachment')
  assert(not G.validate_acf(text({})..'P _obja/count 98\n',p),'duplicate count')
  for _,bad in ipairs({'nan','inf','-1','0','2.5'}) do assert(not G.validate_acf(text({['_obja/count']=bad}),p),'invalid count') end
  assert(G.validate_acf(benign..'P acf/_unrelated '..p.door_object.path:sub(9)..'\nP acf/_unrelated '..p.door_object.path:sub(9)..'\n',p))
  for key,want in pairs(p.signature) do
   assert(not G.validate_acf(text({[key]=tostring(want+1)}),p),key)
   assert(not G.validate_acf(text({})..'P '..key..' '..tostring(want)..'\n',p),key)
  end
  for key,want in pairs(p.object_signature) do
   assert(not G.validate_acf(text({},key),p),key)
   assert(not G.validate_acf(text({})..'P '..key..' '..want..'\n',p),key)
  end
  assert(not G.validate_acf(text({[prefix..'/_v10_att_x_acf_prt_ref']='1'}),p))
  assert(not G.validate_acf(benign..moved,p),'ambiguous attachment')
  for _,key in ipairs({'acf/_cgY','acf/_cgZ'}) do
   for _,bad in ipairs({'nan','inf','-inf','1000000000','invalid'}) do assert(not G.validate_acf(text({[key]=bad}),p),key) end
   assert(not G.validate_acf(text({},key),p),key)
   assert(not G.validate_acf(text({})..'P '..key..' 0\n',p),key)
  end
 end
end
assert(count==15)
print('Geometry contract PASS: 15 profiles, unrelated edits, dynamic CG, reindexing, missing/duplicate/changed geometry and nonfinite inputs')
