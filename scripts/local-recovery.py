"""Capture and restore the private files for a local SQL recovery drill."""
import argparse
import hashlib
import json
import shutil
import subprocess
import sys
from pathlib import Path
from uuid import uuid4
from zipfile import ZIP_DEFLATED, ZipFile

ROOT = Path(__file__).resolve().parents[1]
DATA = ROOT / ".data"
SQL = ROOT / "scripts/sql-backup.py"


def digest(path):
    with path.open("rb") as source:
        return hashlib.file_digest(source, "sha256").hexdigest()


def capture(sql_backup):
    config = DATA / "development.json"
    settings = json.loads(config.read_text(encoding="utf-8-sig"))
    keys = Path(settings["DataProtection__Path"])
    media = Path(settings.get("Media__Path") or keys.parent / "media")
    files = {"development.json": config, ".env": ROOT / ".env", "database.bak": sql_backup}
    for name, directory in (("keys", keys), ("media", media)):
        if not directory.is_dir():
            raise FileNotFoundError(directory)
        for file in directory.rglob("*"):
            if file.is_file():
                files[name + "/" + file.relative_to(directory).as_posix()] = file
    target = DATA / "backups" / ("recovery-" + uuid4().hex + ".zip")
    temporary = target.with_suffix(".partial")
    try:
        with ZipFile(temporary, "x", compression=ZIP_DEFLATED, compresslevel=1) as archive:
            hashes = {}
            for name, file in files.items():
                hashes[name] = digest(file)
                archive.write(file, name)
            archive.writestr("manifest.json", json.dumps(hashes))
        temporary.replace(target)
    finally:
        temporary.unlink(missing_ok=True)
    return target


def restore(bundle):
    target = DATA / "recovery" / uuid4().hex[:12]
    target.mkdir(parents=True, exist_ok=False)
    with ZipFile(bundle) as archive:
        hashes = json.loads(archive.read("manifest.json"))
        for name, expected in hashes.items():
            destination = (target / name).resolve()
            if not destination.is_relative_to(target) or destination == target:
                raise ValueError("Ruta de respaldo inválida")
            destination.parent.mkdir(parents=True, exist_ok=True)
            with archive.open(name) as source, destination.open("xb") as output:
                shutil.copyfileobj(source, output)
            if digest(destination) != expected:
                raise ValueError("El contenido restaurado difiere del manifiesto: " + name)
    result = subprocess.run([sys.executable, str(SQL), "restore", str(target / "database.bak")],
                            cwd=ROOT, check=True, stdout=subprocess.PIPE, text=True)
    database = result.stdout.strip().splitlines()[-1]
    if not database.startswith("EduLearning_Restore_") or not database.removeprefix("EduLearning_Restore_").isalnum():
        raise ValueError("Destino SQL inesperado")
    (target / "database-name").write_text(database, encoding="ascii")
    return target


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    commands = parser.add_subparsers(dest="command", required=True)
    commands.add_parser("capture").add_argument("sql_backup", type=Path)
    commands.add_parser("restore").add_argument("bundle", type=Path)
    args = parser.parse_args()
    print(capture(args.sql_backup) if args.command == "capture" else restore(args.bundle))
