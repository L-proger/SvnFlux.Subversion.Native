"""Build ELF libraries from the same pinned source archives as the Windows builder."""
import hashlib
import json
import os
from pathlib import Path
import shutil
import subprocess
import tarfile
import tempfile
import urllib.request
import zipfile

root = Path(__file__).resolve().parents[1]
pins = json.loads((root / "packaging/sources.json").read_text())["Archives"]
work = root / ".build/linux-x64"
downloads = Path(os.environ.get("SVNFLUX_DOWNLOADS", root / ".build/downloads"))
prefix = work / "install"
native = root / "artifacts/native/linux-x64"
jobs = str(min(12, len(os.sched_getaffinity(0))))


def run(*args, cwd=None):
    subprocess.run(args, cwd=cwd, check=True)


def extract(component, directory):
    pin = pins[component]
    archive = downloads / pin["FileName"]
    if not archive.exists():
        with tempfile.NamedTemporaryFile(dir=downloads, delete=False) as tmp:
            try:
                with urllib.request.urlopen(pin["Url"], timeout=120) as response:
                    shutil.copyfileobj(response, tmp)
                tmp.close()
                verify(Path(tmp.name), pin)
                os.replace(tmp.name, archive)
            finally:
                Path(tmp.name).unlink(missing_ok=True)
    verify(archive, pin)
    if archive.suffix == ".zip":
        with zipfile.ZipFile(archive) as z:
            z.extractall(directory)
    else:
        with tarfile.open(archive) as tar:
            tar.extractall(directory, filter="data")
    return directory / pin["DirectoryName"]


def verify(path, pin):
    with path.open("rb") as stream:
        if hashlib.file_digest(stream, "sha256").hexdigest() != pin["Sha256"]:
            raise ValueError(f"Invalid SHA-256 for {path}")


def cmake(source, *options):
    build = source.parent / ("build-" + source.name)
    run("cmake", "-S", source, "-B", build, "-G", "Ninja", "-DCMAKE_BUILD_TYPE=Release",
        f"-DCMAKE_INSTALL_PREFIX={prefix}", "-DCMAKE_INSTALL_LIBDIR=lib", *options)
    run("cmake", "--build", build, "--parallel", jobs)
    run("cmake", "--install", build)


def configure(source, *options):
    run("./configure", f"--prefix={prefix}", *options, cwd=source)
    run("make", "-j" + jobs, cwd=source)
    run("make", "install", cwd=source)


work.mkdir(parents=True, exist_ok=True)
downloads.mkdir(parents=True, exist_ok=True)
with tempfile.TemporaryDirectory(dir=work, prefix="sources-") as tmp:
    sources = {key: extract(key, Path(tmp)) for key in pins}
    shutil.rmtree(prefix, ignore_errors=True)
    cmake(sources["Zlib"], "-DZLIB_BUILD_TESTING=OFF")
    cmake(sources["Expat"], "-DEXPAT_BUILD_TESTS=OFF", "-DEXPAT_BUILD_EXAMPLES=OFF",
          "-DEXPAT_BUILD_TOOLS=OFF", "-DEXPAT_BUILD_DOCS=OFF")
    os.environ["PKG_CONFIG_PATH"] = str(prefix / "lib/pkgconfig")
    os.environ["LD_LIBRARY_PATH"] = str(prefix / "lib")
    configure(sources["Apr"], "--disable-static")
    configure(sources["AprUtil"], f"--with-apr={prefix}", f"--with-expat={prefix}",
              "--without-berkeley-db", "--without-sqlite3", "--without-pgsql", "--without-mysql",
              "--without-odbc", "--without-ldap", "--disable-static")
    run("scons", "-j" + jobs, "install", f"APR={prefix}", f"APU={prefix}", f"ZLIB={prefix}",
        f"PREFIX={prefix}", f"LIBDIR={prefix}/lib", "OPENSSL=/usr", cwd=sources["Serf"])
    cmake(sources["Subversion"], "-DSVN_ENABLE_PROGRAMS=OFF", "-DSVN_ENABLE_RA_SERF=ON",
          "-DSVN_SQLITE_USE_AMALGAMATION=ON", f"-DSQLITE_AMALGAMATION_DIR={sources['Sqlite']}")

    shutil.rmtree(native, ignore_errors=True)
    native.mkdir(parents=True)
    # NuGet native assets are flat files. Materialize each ELF under its SONAME
    # and let the loader find its bundled dependencies next to it.
    for library in sorted((prefix / "lib").glob("*.so")):
        soname = subprocess.check_output(["patchelf", "--print-soname", library], text=True).strip()
        target = native / soname
        shutil.copyfile(library, target)
        run("patchelf", "--set-rpath", "$ORIGIN", target)

