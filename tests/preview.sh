#!/bin/bash
# معاينة الواجهة على لينكس (للتطوير فقط)
cd "$(dirname "$0")/.." && mcs -langversion:5 -sdk:4.5 -codepage:65001 -define:PREVIEW -out:/tmp/prev/preview.exe src/Core/*.cs src/UI/*.cs tests/Preview.cs -r:System.Windows.Forms -r:System.Drawing || exit 1
export LC_ALL=C.UTF-8 LD_LIBRARY_PATH=/opt/gdip/lib
xvfb-run -a -s "-screen 0 1060x770x24" mono /tmp/prev/preview.exe "$@"
