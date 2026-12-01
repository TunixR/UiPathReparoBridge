# PROTOTYPE helper (ReparoHome#77): every .settings folder Studio has written on the VM, with its files.
Get-ChildItem C:\Users\reparo -Recurse -Directory -Force -Filter .settings -ErrorAction SilentlyContinue | Select-Object -First 15 | ForEach-Object {
  "== $($_.FullName)"
  Get-ChildItem $_.FullName -Recurse -File -Force | ForEach-Object { "-- $($_.FullName.Substring($_.FullName.IndexOf('.settings'))) ($($_.Length) B)"; Get-Content $_.FullName -Raw | Select-Object -First 1 }
}
