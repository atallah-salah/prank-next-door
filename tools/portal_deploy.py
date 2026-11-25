# Scoped digest deploy to the shared atallah-games portal: fresh remote production baseline
# + replace only /hell/* + add one card to the live index.html. Run under flock /workspace/atallah-games-deploy.lock.
import os, sys, json, hashlib, urllib.request, urllib.parse, time
SITE="20ff20a5-36e4-42a7-bd35-fd7723a6e0b1"; API="https://api.netlify.com/api/v1"; TOK=os.environ["NETLIFY_AUTH_TOKEN"]
LOCAL="/workspace/hell/Build/WebGL"; PFX="/hell/"; EVID="/workspace/hell/deploy-evidence"; os.makedirs(EVID, exist_ok=True)
def req(method, path, data=None, ctype="application/json", raw=False):
    h={"Authorization":"Bearer "+TOK}
    if data is not None: h["Content-Type"]=ctype
    r=urllib.request.Request(API+path, data=data, headers=h, method=method)
    with urllib.request.urlopen(r, timeout=300) as f:
        b=f.read(); return b if raw else (json.loads(b) if b else None)
def files_map():
    out=[]; page=1
    while True:
        p=req("GET",f"/sites/{SITE}/files?page={page}&per_page=100"); out+=p
        if len(p)<100: break
        page+=1
    return {f["path"]:f["sha"] for f in out}
sha=lambda b: hashlib.sha1(b).hexdigest()
site=req("GET",f"/sites/{SITE}"); base=site["published_deploy"]["id"]; print("baseline deploy", base)
remote=files_map(); print("remote files", len(remote))
# live index.html straight from the immutable baseline deploy permalink, sha-verified against the file inventory
# original stored bytes via the documented file API (served HTML gets a hosting comment injected, so don't use it)
old_index=req("GET",f"/sites/{SITE}/files/index.html", None, "application/vnd.bitballoon.v1.raw", raw=True) if False else None
_r=urllib.request.Request(API+f"/sites/{SITE}/files/index.html", headers={"Authorization":"Bearer "+TOK,"Content-Type":"application/vnd.bitballoon.v1.raw"})
with urllib.request.urlopen(_r, timeout=60) as f: old_index=f.read()
assert sha(old_index)==remote["/index.html"], "index sha mismatch (hosting transformed html?)"
old_index=old_index.decode()
card='<a class="card" href="/hell/"><img src="/hell/thumb.jpg" alt="Prank Next Door"><div class="info"><h2>Prank Next Door</h2><span>Prank-the-neighbour stealth puzzle &middot; 3 seasons &middot; 10 episodes</span></div></a>\n'
if 'href="/hell/"' in old_index: new_index=old_index
else:
    i=old_index.index('<div class="card soon">'); new_index=old_index[:i]+card+old_index[i:]
newmap={k:v for k,v in remote.items() if not k.startswith(PFX)}
blobs={}
for root,_,fs in os.walk(LOCAL):
    for f in fs:
        fp=os.path.join(root,f); b=open(fp,"rb").read(); p=PFX+os.path.relpath(fp,LOCAL)
        newmap[p]=sha(b); blobs[p]=b
nb=new_index.encode(); newmap["/index.html"]=sha(nb); blobs["/index.html"]=nb
changed=sorted(k for k in newmap if remote.get(k)!=newmap[k]); removed=sorted(set(remote)-set(newmap))
print("changed", changed); print("removed", removed)
assert all(k.startswith(PFX) or k=="/index.html" for k in changed+removed), "unexpected change outside scope"
d=req("POST",f"/sites/{SITE}/deploys", json.dumps({"files":{k.lstrip('/'):v for k,v in newmap.items()},"draft":True}).encode())
did=d["id"]; need=d.get("required",[]); print("draft", did, "required", len(need))
bysha={}
for p,b in blobs.items(): bysha.setdefault(sha(b),p)
for s in need:
    assert s in bysha, "unexpected required digest "+s
    p=bysha[s]; req("PUT",f"/deploys/{did}/files/"+urllib.parse.quote(p.lstrip('/')), blobs[p], "application/octet-stream"); print("uploaded",p)
for _ in range(60):
    st=req("GET",f"/deploys/{did}")["state"]
    if st=="ready": break
    time.sleep(3)
print("draft state", st); assert st=="ready"
# Verify draft vs planned map using API SHA1 listings only (no CDN downloads).
def deploy_file_map(deploy_id):
    out=[]; page=1
    while True:
        chunk=req("GET", f"/deploys/{deploy_id}/files?page={page}&per_page=100")
        if not chunk: break
        out+=chunk
        if len(chunk)<100: break
        page+=1
    return {f["path"]:f["sha"] for f in out}
draft_map=deploy_file_map(did)
exp={k.lower():v for k,v in newmap.items()}; got={k.lower():v for k,v in draft_map.items()}
bad=sorted(k for k in set(exp)|set(got) if exp.get(k)!=got.get(k))
assert not bad, "draft API digest mismatch "+str(bad[:20])+" count="+str(len(bad))
print("DIGEST_COMPARE draft_files", len(draft_map), "ok")
if "--dry" in sys.argv: print("dry run: not activating"); sys.exit(0)
cur=req("GET",f"/sites/{SITE}")["published_deploy"]["id"]
assert cur==base, f"production changed meanwhile ({cur}); rerun"
req("POST",f"/sites/{SITE}/deploys/{did}/restore"); time.sleep(5)
after=files_map(); pub=req("GET",f"/sites/{SITE}")["published_deploy"]["id"]
print("published", pub)
bad=[k for k in newmap if after.get(k)!=newmap[k]]+[k for k in after if k not in newmap]
print("post-verify mismatches", bad)
json.dump({"baseline":base,"draft":did,"published":pub,"changed":changed,"removed":removed,"mismatches":bad,"time":time.strftime("%Y-%m-%d %H:%M:%S %z")}, open(EVID+"/deploy-"+did+".json","w"), indent=1)
