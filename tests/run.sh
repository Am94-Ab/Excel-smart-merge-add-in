#!/bin/bash
cd "$(dirname "$0")/.." && mcs -langversion:5 -sdk:4.5 -codepage:65001 -out:/tmp/tests.exe src/Core/*.cs src/UI/*.cs src/Excel/*.cs tests/Tests.cs tests/Tests2.cs tests/Bench.cs tests/FakeExcel.cs -r:System.Windows.Forms -r:System.Drawing && LC_ALL=C.UTF-8 mono /tmp/tests.exe "$@"
