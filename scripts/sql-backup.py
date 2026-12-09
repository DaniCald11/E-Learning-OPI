"""Local SQL Server full backups and isolated restores for the development stack."""
import argparse
from contextlib import contextmanager
from datetime import datetime, timezone
from pathlib import Path
import subprocess
from uuid import uuid4

ROOT = Path(__file__).resolve().parents[1]
BACKUPS = ROOT / ".data" / "backups"
COMPOSE = ["docker", "compose", "exec", "-T", "sqlserver"]
SQLCMD = ('SQLCMDPASSWORD="$MSSQL_SA_PASSWORD" exec /opt/mssql-tools18/bin/sqlcmd '
          '-S localhost -U sa -C -b -r 1 -h -1 -s "|" -W')


def execute(args, **kwargs):
    return subprocess.run(COMPOSE + args, cwd=ROOT, check=True, **kwargs)


def sql(statement):
    return execute(["sh", "-c", SQLCMD], input="SET NOCOUNT ON;\n" + statement + "\nGO\n",
                   capture_output=True, text=True).stdout


@contextmanager
def staging():
    directory = "/tmp/edulearning-" + uuid4().hex
    execute(["mkdir", "-m", "700", directory])
    path = directory + "/database.bak"
    try:
        yield path
    finally:
        execute(["rm", "-f", "--", path])
        execute(["rmdir", "--", directory])


def backup():
    BACKUPS.mkdir(parents=True, exist_ok=True)
    stamp = datetime.now(timezone.utc).strftime("%Y%m%dT%H%M%SZ")
    target = BACKUPS / f"EduLearning-{stamp}-{uuid4().hex[:8]}.bak"
    partial = target.with_suffix(".partial")
    try:
        with staging() as path:
            sql(f"BACKUP DATABASE [EduLearning] TO DISK=N'{path}' WITH COPY_ONLY, COMPRESSION, CHECKSUM;")
            sql(f"RESTORE VERIFYONLY FROM DISK=N'{path}' WITH CHECKSUM;")
            with partial.open("xb") as output:
                execute(["cat", path], stdout=output)
        partial.replace(target)
    finally:
        partial.unlink(missing_ok=True)
    print(target, flush=True)


def restore(source):
    source = source.resolve(strict=True)
    if not source.is_file():
        raise ValueError("Se requiere un archivo .bak local.")
    database = "EduLearning_Restore_" + uuid4().hex[:12]
    with staging() as path:
        with source.open("rb") as stream:
            execute(["sh", "-c", 'cat > "$1"', "restore", path], stdin=stream)
        sql(f"RESTORE VERIFYONLY FROM DISK=N'{path}' WITH CHECKSUM;")
        rows = sql(f"RESTORE FILELISTONLY FROM DISK=N'{path}';").splitlines()
        moves = []
        for row in filter(str.strip, rows):
            name, _, kind, *_ = row.split("|")
            if kind not in ("D", "L"):
                raise ValueError("Tipo de archivo SQL no soportado.")
            logical = name.replace("'", "''")
            extension = "ldf" if kind == "L" else ("mdf" if not moves else "ndf")
            moves.append(f"MOVE N'{logical}' TO N'/var/opt/mssql/data/{database}_{len(moves)}.{extension}'")
        if not moves:
            raise ValueError("El respaldo no contiene archivos de base de datos.")
        sql(f"IF DB_ID(N'{database}') IS NOT NULL THROW 51000, 'Destino ocupado', 1;\n"
            f"RESTORE DATABASE [{database}] FROM DISK=N'{path}' WITH CHECKSUM, RECOVERY, " + ", ".join(moves) + ";")
        sql(f"DBCC CHECKDB ([{database}]) WITH NO_INFOMSGS, ALL_ERRORMSGS;")
    print(database, flush=True)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    commands = parser.add_subparsers(dest="command", required=True)
    commands.add_parser("backup")
    commands.add_parser("restore").add_argument("file", type=Path)
    args = parser.parse_args()
    try:
        if args.command == "backup":
            backup()
        else:
            restore(args.file)
    except subprocess.CalledProcessError as error:
        if error.stderr:
            print(error.stderr.strip())
        raise SystemExit(error.returncode)
