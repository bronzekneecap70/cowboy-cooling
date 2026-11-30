"""Downloads the UI fonts at build time (they are not stored in the repository).

Rye by Nicole Fally (titles) and Zilla Slab SemiBold by Typotheque for Mozilla (body text),
both SIL Open Font License 1.1, from the Google Fonts repository.
The files are pinned to one commit and checked with SHA-256, so the build always gets
exactly these bytes. The license text is built into the program next to the font.
"""
import hashlib
import os
import urllib.request

COMMIT = "5026800714d07231937d92eb4cceabf06e05d74e"
BASE = f"https://raw.githubusercontent.com/google/fonts/{COMMIT}/ofl/"
# local name -> (path in the Google Fonts repository, SHA-256)
FILES = {
    "Rye-Regular.ttf": ("rye/Rye-Regular.ttf", "b7edee5e615ae1b6b07e9d030c1309152bf3672a0e8a2a46293e273730f5adba"),
    "OFL.txt": ("rye/OFL.txt", "399b33eb38cdfc76b8665defa5f81d52e8193d630ad5858c893db6bc20031bc9"),
    "ZillaSlab-SemiBold.ttf": ("zillaslab/ZillaSlab-SemiBold.ttf", "aafcb295b88d520357db1ecf9a1c3167055e87e9ddf5f63e560cbd139ec2805e"),
    "ZillaSlab-OFL.txt": ("zillaslab/OFL.txt", "240b385d3ec8c8d5c1d4af2bbba6ac72bac0309a80c1a8ff112c168643cc6811"),
}
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "fonts")


def _sha256(data: bytes) -> str:
    return hashlib.sha256(data).hexdigest()


def fetch() -> None:
    os.makedirs(OUT, exist_ok=True)
    for name, (remote, expected) in FILES.items():
        path = os.path.join(OUT, name)
        if os.path.exists(path):
            with open(path, "rb") as f:
                if _sha256(f.read()) == expected:
                    continue
        with urllib.request.urlopen(BASE + remote, timeout=60) as response:
            data = response.read()
        if _sha256(data) != expected:
            raise SystemExit(f"{name}: checksum does not match. Build stopped.")
        with open(path, "wb") as f:
            f.write(data)


if __name__ == "__main__":
    fetch()
