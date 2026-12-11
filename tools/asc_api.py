# App Store Connect API helper (JWT with the INIS CI key). Key file: ~/.appstoreconnect/private_keys/AuthKey_<KID>.p8
# Usage: from asc_api import get, req  (see HANDOFF for the app/version ids)
import jwt, time, requests, sys, json, os
KID="R9477ZYG6X"; ISS="e3f301c3-ed01-43e1-ac76-3645c1898d6c"
KEY=open(os.path.expanduser(f"~/.appstoreconnect/private_keys/AuthKey_{KID}.p8")).read()
B="https://api.appstoreconnect.apple.com/v1/"
def tok(): return jwt.encode({"iss":ISS,"iat":int(time.time()),"exp":int(time.time())+1100,"aud":"appstoreconnect-v1"},KEY,algorithm="ES256",headers={"kid":KID})
def req(m, path, body=None, params=None):
  url=path if path.startswith("http") else B+path
  r=requests.request(m,url,headers={"Authorization":"Bearer "+tok(),"Content-Type":"application/json"},json=body,params=params)
  if r.status_code>=400: print("HTTP",r.status_code,r.text[:1500],file=sys.stderr)
  return r.json() if r.text else {}
def get(p,**kw): return req("GET",p,params=kw or None)
