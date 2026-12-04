import sys
import zipfile
from xml.etree import ElementTree

package = zipfile.ZipFile(sys.argv[1])
nuspec = next(name for name in package.namelist() if name.endswith(".nuspec"))
dependencies = ElementTree.fromstring(package.read(nuspec)).iterfind(".//{*}dependency")
errors = []
for dependency in dependencies:
    name, version = dependency.get("id"), dependency.get("version")
    if name.lower().startswith(("uipath.", "system.activities")):
        errors.append(f"{name}: the Robot brings its own")
    if not version[0].isdigit():
        errors.append(f"{name} {version}: ask for a minimum version, such as 13.0.1")
sys.exit("\n".join(errors) or 0)
