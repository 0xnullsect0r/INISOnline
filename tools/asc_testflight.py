# Newest build: list, or "ship" = add it to the public TestFlight group + submit beta review. Same uv command as asc_version.py.
import sys; sys.path.insert(0, __import__("os").path.dirname(__file__))
from asc_api import get, req
bs = get("builds", **{"filter[app]": "6783459844", "sort": "-uploadedDate", "limit": "3", "include": "preReleaseVersion"})
pv = {i["id"]: i["attributes"]["version"] for i in bs.get("included", []) if i["type"] == "preReleaseVersions"}
for b in bs["data"]:
    a = b["attributes"]; print(b["id"], a["version"], a["processingState"], a["uploadedDate"], pv.get(b["relationships"]["preReleaseVersion"]["data"]["id"]))
if len(sys.argv) > 1 and sys.argv[1] == "ship":
    b = bs["data"][0]
    assert b["attributes"]["processingState"] == "VALID"
    g = [x for x in get("betaGroups", **{"filter[app]": "6783459844"})["data"] if x["attributes"]["name"] == "INIS beta (public link)"][0]
    req("POST", f"betaGroups/{g['id']}/relationships/builds", {"data": [{"type": "builds", "id": b["id"]}]})
    r = req("POST", "betaAppReviewSubmissions", {"data": {"type": "betaAppReviewSubmissions", "relationships": {"build": {"data": {"type": "builds", "id": b["id"]}}}}})
    print("submitted", r.get("data", {}).get("attributes"))
