#!/usr/bin/env python3
"""Probe public payer provider-directory FHIR endpoints (CMS-9115 Plan-Net). Read-only: metadata plus one small page of each resource.
Usage: probe_payer_fhir.py slug=base_url [slug=base_url ...]   Prints one JSON object per payer."""
import json, sys, time, urllib.request, urllib.error

H = {"Accept": "application/fhir+json", "User-Agent": "npidata-endpoint-survey/1.0 (+https://npidata.cc)"}
NPI = "http://hl7.org/fhir/sid/us-npi"

def get(url):
    t = time.time()
    try:
        with urllib.request.urlopen(urllib.request.Request(url, headers=H), timeout=40) as r:
            return r.status, json.loads(r.read().decode("utf-8", "replace")), time.time() - t
    except urllib.error.HTTPError as e:
        return e.code, None, time.time() - t
    except Exception as e:  # noqa: BLE001
        return type(e).__name__, None, time.time() - t

def probe(slug, base):
    base = base.rstrip("/")
    out = {"slug": slug, "base": base}
    code, cs, secs = get(base + "/metadata")
    out["metadata"] = code
    if cs:
        out["fhirVersion"] = cs.get("fhirVersion")
        out["software"] = (cs.get("software") or {}).get("name")
        out["resources"] = sorted(r["type"] for rest in cs.get("rest", []) for r in rest.get("resource", []))
        out["igs"] = cs.get("instantiates") or cs.get("implementationGuide") or []
        out["security"] = [c.get("code") for rest in cs.get("rest", []) for c in (rest.get("security", {}).get("service") or []) for c in c.get("coding", [])]
    for rt in ("PractitionerRole", "Practitioner", "InsurancePlan", "Organization"):
        code, b, secs = get(f"{base}/{rt}?_count=20")
        r = {"status": code, "seconds": round(secs, 2)}
        if b and b.get("resourceType") == "Bundle":
            entries = [e.get("resource", {}) for e in b.get("entry", [])]
            r["entries"] = len(entries)
            r["total"] = b.get("total")
            r["next"] = any(l.get("relation") == "next" for l in b.get("link", []))
            if rt in ("PractitionerRole", "Practitioner") and entries:
                npis = 0
                for e in entries:
                    ids = e.get("identifier") or []
                    pr = e.get("practitioner") or {}
                    ids = ids + ([pr.get("identifier")] if isinstance(pr.get("identifier"), dict) else [])
                    if any((i or {}).get("system") == NPI or any(c.get("code") == "NPI" for c in ((i or {}).get("type") or {}).get("coding", [])) for i in ids):
                        npis += 1
                r["withNpiIdentifier"] = npis
            if rt == "PractitionerRole" and entries:
                r["hasNetworkExtension"] = any("network" in json.dumps(e.get("extension", [])).lower() for e in entries)
                r["hasNewPatients"] = any("newpatient" in json.dumps(e.get("extension", [])).lower() or "newpatients" in json.dumps(e).lower() for e in entries)
        out[rt] = r
    return out

for arg in sys.argv[1:]:
    slug, base = arg.split("=", 1)
    print(json.dumps(probe(slug, base)), flush=True)
