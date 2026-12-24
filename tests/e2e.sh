#!/bin/bash
cd "$(dirname "$0")/.." && mcs -langversion:5 -sdk:4.5 -codepage:65001 -out:/tmp/e2e.exe src/Core/*.cs src/UI/*.cs src/Excel/*.cs tests/FakeExcel.cs tests/Tests.cs tests/Tests2.cs tests/Bench.cs tests/EndToEnd.cs -main:EndToEnd -r:System.Windows.Forms -r:System.Drawing -r:System.Xml || exit 1
LC_ALL=C.UTF-8 LD_LIBRARY_PATH=/opt/gdip/lib timeout -k 2 60 xvfb-run -a mono /tmp/e2e.exe 2>&1 | grep -v Gtk
