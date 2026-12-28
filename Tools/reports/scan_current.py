import os, hashlib, re, json, sys
ROOT=r"D:\Program Developing\Thai_OpenUtau"
EXCLUDE_DIRS={".git","bin","obj","_snapshots","Publish","Published","TestResults",".vs","node_modules","__pycache__",".tmp.driveupload"}
# runtimes are binaries - count but excluded from content scan
EXCLUDE_CONTENT={"runtimes","runtime"}
counts={}
total=0
bat_nonascii=[]; bom_files=[]; dup_names={}; arpasing=[]
empty_catch=[]; async_void=[]; todo=[]
secret_pat=re.compile(r'(?i)(api[_-]?key|password\s*=|secret\s*=|token\s*=)\s*["\'][^"\']{8,}')
secrets=[]
for dirpath,dirnames,filenames in os.walk(ROOT):
    rel=os.path.relpath(dirpath,ROOT)
    parts=set(rel.split(os.sep))
    dirnames[:]=[d for d in dirnames if d not in EXCLUDE_DIRS]
    if parts & EXCLUDE_CONTENT:
        continue
    for f in filenames:
        p=os.path.join(dirpath,f)
        rp=os.path.relpath(p,ROOT)
        total+=1
        ext=os.path.splitext(f)[1].lower() or "(none)"
        counts[ext]=counts.get(ext,0)+1
        dup_names.setdefault(f.lower(),[]).append(rp)
        if re.search(r'\(\d+\)| - Copy',f): dup_names.setdefault("__paren__",[]).append(rp)
        if f=="arpasing.yaml" or rp.endswith("arpasing.template.yaml"):
            h=hashlib.sha256(open(p,'rb').read()).hexdigest()
            arpasing.append((rp,h))
        if ext in (".cs",".axaml",".py",".bat",".cmd",".ps1",".md",".yaml",".yml",".json",".toml",".xml"):
            try: data=open(p,'rb').read()
            except: continue
            if data.startswith(b'\xef\xbb\xbf'): bom_files.append(rp)
            if ext in (".bat",".cmd"):
                try:
                    t=data.decode('utf-8',errors='strict')
                    if any(ord(c)>127 for c in t): bat_nonascii.append(rp)
                except: bat_nonascii.append(rp+"(decode-fail)")
            if ext==".cs" and len(data)<2_000_000:
                t=data.decode('utf-8',errors='ignore')
                if "async void" in t: async_void.append(rp)
                if re.search(r'catch\s*(\([^)]*\))?\s*\{\s*\}',t): empty_catch.append(rp)
                for i,line in enumerate(t.splitlines(),1):
                    if "TODO" in line or "FIXME" in line or "HACK" in line: todo.append(f"{rp}:{i}")
                    if secret_pat.search(line): secrets.append(f"{rp}:{i}")
print("TOTAL_IN_SCOPE",total)
print("TOP_EXT",json.dumps(sorted(counts.items(),key=lambda x:-x[1])[:20],ensure_ascii=False))
print("BAT_NONASCII",len(bat_nonascii),bat_nonascii[:20])
print("BOM_FILES",len(bom_files)); [print(" BOM",x) for x in bom_files[:40]]
print("ARPASING",arpasing)
print("ASYNC_VOID",len(async_void),async_void[:20])
print("EMPTY_CATCH",len(empty_catch),empty_catch[:20])
print("TODO_COUNT",len(todo)); [print(" TODO",x) for x in todo[:30]]
print("SECRET_HITS",len(secrets),secrets[:20])
dups={k:v for k,v in dup_names.items() if len(v)>1 and k!="__paren__"}
print("DUP_BASENAME_GROUPS",len(dups))
for k,v in list(dups.items())[:30]: print(" DUP",k,v[:4])
# phantom check My_Mapping
mm=open(os.path.join(ROOT,"My_Mapping.md"),encoding='utf-8',errors='ignore').read()
paths=re.findall(r'`([^`]+\.(?:cs|axaml|bat|yaml|json|csproj))`',mm)
phantom=[p for p in paths if not os.path.exists(os.path.join(ROOT,p.replace("/",os.sep)))]
print("MAPPING_PATHS",len(paths),"PHANTOM",len(phantom),phantom[:20])
# git runtime diff
import subprocess
r=subprocess.run(["git","diff","--stat","--","runtime/","runtimes/"],cwd=ROOT,capture_output=True,text=True)
print("GIT_RUNTIME_DIFF:",r.stdout[:500] or "(none)")
r=subprocess.run(["git","status","--porcelain"],cwd=ROOT,capture_output=True,text=True)
print("GIT_DIRTY_LINES",len(r.stdout.splitlines()))
