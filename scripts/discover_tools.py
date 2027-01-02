"""Refresh the offline reference list. Never download or execute project code."""
import datetime
import json
import re
import sys
import urllib.request
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
TARGET = ROOT / "cloud/app/src/device/assets/tools.tsv"
TOPICS = ("text-to-image", "video-editing", "code-generation")
# A search match alone never authorizes a provider or installs software.
REVIEW = {
    "text-to-image": ("leejet/stable-diffusion.cpp", "lucidrains/DALLE2-pytorch"),
    "video-editing": ("heygen-com/hyperframes", "jub0t/Concat"),
    "code-generation": ("CodebuffAI/freebuff", "amplication/amplication"),
}


class NoRedirect(urllib.request.HTTPRedirectHandler):
    def redirect_request(self, *args):
        return None


def fetch(url):
    request = urllib.request.Request(url, headers={"User-Agent": "YourAssistantAgent-Dev-catalog"})
    with urllib.request.build_opener(NoRedirect).open(request, timeout=12) as response:
        data = response.read(500001)
    if len(data) > 500000:
        raise ValueError("response too large")
    return data.decode("utf-8")


def candidates(topic, data):
    if data.get("incomplete_results") is not False:
        raise ValueError("incomplete search")
    for item in data["items"]:
        name = item.get("full_name")
        if (not isinstance(name, str) or not re.fullmatch(r"[\w.-]+/[\w.-]+", name, re.ASCII)
                or item.get("archived") is not False or item.get("private") is not False
                or item.get("html_url") != "https://github.com/" + name
                or topic not in item.get("topics", [])):
            continue
        license_id = (item.get("license") or {}).get("spdx_id")
        if not isinstance(license_id, str) or not re.fullmatch(r"[A-Za-z0-9.+-]{1,48}", license_id):
            license_id = "NOASSERTION"
        yield name, license_id


def refresh(read=fetch):
    sys.path.insert(0, str(ROOT / "cloud"))
    from provider_router import CLASSIC_DOCS, classic_matches
    date = datetime.datetime.now(datetime.timezone.utc).date().isoformat()
    rows = []
    for topic in TOPICS:
        url = f"https://api.github.com/search/repositories?q=topic%3A{topic}+archived%3Afalse&sort=stars&per_page=5"
        matches = dict(candidates(topic, json.loads(read(url))))
        for name in matches.keys() - set(REVIEW[topic]):
            print("Review only", topic, name)
        for name in REVIEW[topic]:
            if name in matches:
                rows.append("\t".join([topic, date, name, matches[name]]))
        if not set(matches).intersection(REVIEW[topic]):
            raise ValueError("review new candidates for " + topic)
    if not classic_matches(read(CLASSIC_DOCS)):
        raise ValueError("review Classic quota changes")
    return "\n".join(rows) + "\n"


if __name__ == "__main__":
    content = refresh()
    temp = TARGET.with_suffix(".tmp")
    temp.write_bytes(content.encode("utf-8"))
    temp.replace(TARGET)
