#!/bin/sh
# Turns a self-contained linux-x64 publish folder into tar.gz, .deb and, when
# rpmbuild is available, .rpm. Usage: package.sh <publish-dir> <out-dir>
set -eu
publish=$(cd "$1" && pwd)
mkdir -p "$2"; out=$(cd "$2" && pwd)
repo=$(cd "$(dirname "$0")/../.." && pwd)
version=$(sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' "$repo/Hellenika.Linux/Hellenika.Linux.csproj")
package_version=$(printf '%s' "$version" | tr '-' '~')
[ -x "$publish/hellenika" ] || [ -f "$publish/hellenika" ] || { echo "No hellenika binary in $publish" >&2; exit 1; }
[ -f "$publish/Data/hellenika-content.zip" ] || { echo "Missing corpus in $publish/Data" >&2; exit 1; }

# Build on a native filesystem so that permissions survive (also under WSL).
stage=$(mktemp -d); trap 'rm -rf "$stage"' EXIT
root="$stage/root"
mkdir -p "$root/opt/hellenika" "$root/usr/bin" "$root/usr/share/applications" "$root/usr/share/icons/hicolor/scalable/apps"
cp -r "$publish/." "$root/opt/hellenika/"
find "$root/opt/hellenika" -type d -exec chmod 755 {} +
find "$root/opt/hellenika" -type f -exec chmod 644 {} +
chmod 755 "$root/opt/hellenika/hellenika"
[ ! -f "$root/opt/hellenika/createdump" ] || chmod 755 "$root/opt/hellenika/createdump"
ln -s /opt/hellenika/hellenika "$root/usr/bin/hellenika"
cp "$repo/installer/linux/hellenika.desktop" "$root/usr/share/applications/"
cp "$repo/Hellenika.Desktop.Wpf/Resources/App15-preview.svg" "$root/usr/share/icons/hicolor/scalable/apps/hellenika.svg"

name="hellenika-$version-linux-x64"
cp -r "$root/opt/hellenika" "$stage/$name"
cp "$repo/installer/linux/hellenika.desktop" "$repo/installer/linux/README.txt" "$stage/$name/"
tar -C "$stage" -czf "$out/$name.tar.gz" "$name"

mkdir -p "$root/DEBIAN"
cat > "$root/DEBIAN/control" <<CONTROL
Package: hellenika
Version: $package_version
Architecture: amd64
Maintainer: HELLENIKA <noreply@github.com>
Installed-Size: $(du -sk "$root/opt" | cut -f1)
Depends: libc6, libfontconfig1, libfreetype6, libx11-6, libice6, libsm6, libicu78 | libicu76 | libicu74 | libicu72 | libicu70 | libicu67 | libicu66, fonts-dejavu-core
Recommends: cups-client, speech-dispatcher, xdg-utils
Section: education
Priority: optional
Description: Offline library of ancient Greek literature
 Ancient Greek texts with Modern Greek and English renderings, search,
 bookmarks and notes. Works without a network connection.
CONTROL
dpkg-deb --root-owner-group -Zgzip --build "$root" "$out/hellenika_${package_version}_amd64.deb" >/dev/null
rm -rf "$root/DEBIAN"

if command -v rpmbuild >/dev/null 2>&1; then
  cat > "$stage/hellenika.spec" <<SPEC
Name: hellenika
Version: $package_version
Release: 1
Summary: Offline library of ancient Greek literature
License: See /opt/hellenika/licenses
BuildArch: x86_64
AutoReqProv: no
Requires: libfontconfig.so.1()(64bit), libfreetype.so.6()(64bit), libX11.so.6()(64bit), libICE.so.6()(64bit), libSM.so.6()(64bit)
Requires: (libicu or libicu78 or libicu77 or libicu76 or libicu75 or libicu74 or libicu73)
%global __os_install_post %{nil}
%global debug_package %{nil}
%global _build_id_links none
%description
Ancient Greek texts with Modern Greek and English renderings, search,
bookmarks and notes. Works without a network connection.
%install
cp -a "$root/." %{buildroot}/
%files
/opt/hellenika
/usr/bin/hellenika
/usr/share/applications/hellenika.desktop
/usr/share/icons/hicolor/scalable/apps/hellenika.svg
SPEC
  rpmbuild -bb --define "_topdir $stage/rpm" --define "_rpmdir $out" --define "_binary_payload w6.gzdio" "$stage/hellenika.spec" >/dev/null
  find "$out" -mindepth 2 -name '*.rpm' -exec mv {} "$out/" \;
  rmdir "$out/x86_64" 2>/dev/null || true
fi
( cd "$out" && for file in *.tar.gz *.deb *.rpm; do [ ! -f "$file" ] || sha256sum "$file" > "$file.sha256"; done )
ls -l "$out"
