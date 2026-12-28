# App Store version: status | create | submit [version]. Run: uv run --no-project --with pyjwt[crypto] --with requests python -I tools/asc_version.py status 2.0.3
import sys, json; sys.path.insert(0, __import__("os").path.dirname(__file__))
from asc_api import get, req
APP = "6783459844"; VER = sys.argv[2] if len(sys.argv) > 2 else "2.0.3"; step = sys.argv[1]
WHATS = __import__("os").environ.get("WHATS_NEW") or "The draft now shows in the game log: each round, what you kept, and how many cards went to whom (other players' picks stay hidden). The Seasons of Inis option is marked experimental while its last cards are finished."
def version():
    v = [x for x in get(f"apps/{APP}/appStoreVersions", limit="5")["data"] if x["attributes"]["versionString"] == VER]
    return v[0] if v else None
if step == "status":
    v = version(); print(v and (v["id"], v["attributes"]["appStoreState"]))
    b = get("builds", **{"filter[app]": APP, "sort": "-uploadedDate", "limit": "2", "include": "preReleaseVersion"})
    for x in b["data"]: print(x["id"], x["attributes"]["version"], x["attributes"]["processingState"], x["attributes"].get("usesNonExemptEncryption"))
if step == "create":
    v = version() or req("POST", "appStoreVersions", {"data": {"type": "appStoreVersions", "attributes": {"platform": "IOS", "versionString": VER, "releaseType": "AFTER_APPROVAL"}, "relationships": {"app": {"data": {"type": "apps", "id": APP}}}}})["data"]
    print("version", v["id"], v["attributes"]["appStoreState"])
    b = get("builds", **{"filter[app]": APP, "sort": "-uploadedDate", "limit": "1"})["data"][0]
    print("build", b["attributes"]["version"], b["attributes"]["processingState"])
    assert b["attributes"]["processingState"] == "VALID"
    req("PATCH", f"appStoreVersions/{v['id']}/relationships/build", {"data": {"type": "builds", "id": b["id"]}})
    for l in get(f"appStoreVersions/{v['id']}/appStoreVersionLocalizations")["data"]:
        req("PATCH", f"appStoreVersionLocalizations/{l['id']}", {"data": {"type": "appStoreVersionLocalizations", "id": l["id"], "attributes": {"whatsNew": WHATS}}})
        print("loc", l["attributes"]["locale"])
if step == "submit":
    v = version()
    rs = req("POST", "reviewSubmissions", {"data": {"type": "reviewSubmissions", "attributes": {"platform": "IOS"}, "relationships": {"app": {"data": {"type": "apps", "id": APP}}}}})["data"]
    req("POST", "reviewSubmissionItems", {"data": {"type": "reviewSubmissionItems", "relationships": {"reviewSubmission": {"data": {"type": "reviewSubmissions", "id": rs["id"]}}, "appStoreVersion": {"data": {"type": "appStoreVersions", "id": v["id"]}}}}})
    r = req("PATCH", f"reviewSubmissions/{rs['id']}", {"data": {"type": "reviewSubmissions", "id": rs["id"], "attributes": {"submitted": True}}})
    print("submission", rs["id"], r.get("data", {}).get("attributes"))
