"""Run with python -m unittest discover -s tests."""
import hashlib
import json
import sys
import tempfile
import unittest
from collections import Counter
from datetime import datetime
from pathlib import Path
from zipfile import ZipFile

from openpyxl import load_workbook, Workbook
sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "tools"))
from migrate import migrate
ROOT = Path(__file__).resolve().parents[1]

class Migration(unittest.TestCase):
    def test_uploaded_v12(self):
        src = ROOT / "demo/original/PTCC_MASTER.xlsx"
        with tempfile.TemporaryDirectory() as tmp:
            out = Path(tmp)
            migrate(src, out)
            self.assertEqual(src.read_bytes(), (out/"original.xlsx").read_bytes())
            with ZipFile(out/"original.xlsx") as z:
                self.assertTrue(any("slicerCaches" in n for n in z.namelist()))
            raw = load_workbook(src,read_only=True,data_only=True)
            expected = Counter((sheet,str(row[0]),row[4],row[6]) for sheet in ("Month","Quarter")
                               for row in list(raw[sheet].values)[11:] if row[6] is not None)
            manifest = json.loads((out/"provenance.json").read_text())
            self.assertEqual(expected, Counter((m["sheet"],m["date"],m["task"],m["marker"]) for m in manifest["markers"]))
            self.assertTrue(all(m["shift"] is None for m in manifest["markers"]))
            wb = load_workbook(out/"GTM_MASTER.xlsx")
            self.assertEqual(wb.sheetnames,["Tasks","Month","Quarter"])
            self.assertEqual([r[0] for r in list(wb["Tasks"].values)[1:]],[r[0] for r in list(raw["Tasks"].values)[1:]])
            self.assertEqual(wb["Tasks"]["Q2"].value,"每日交接")
            self.assertEqual(wb["Tasks"]["H2"].value,raw["Tasks"]["H2"].value)
            for sheet in ("Month","Quarter"):
                exported=[r for r in list(wb[sheet].values)[4:] if r[10] is not None]
                self.assertEqual(Counter((str(r[1]),r[5],r[10]) for r in exported),
                                 Counter((d,t,s) for (n,d,t,s),count in expected.items() if n==sheet for _ in range(count)))
    def test_v11_matrix(self):
        with tempfile.TemporaryDirectory() as tmp:
            wb=Workbook();t=wb.active;t.title="Tasks"
            template=load_workbook(ROOT/"assets/PTCC_MASTER.xlsx",read_only=True)
            t.append([c.value for c in next(template["Tasks"].iter_rows(max_col=15))]);t.append(["OLD-1","Mẫu"])
            for name in ("Week","Month","Quarter"):
                s=wb.create_sheet(name);s["A4"]="Task_ID";s["B4"]=datetime(2026,3,31)
                s["A5"]="OLD-1";s["B5"]="✓";s["B1"]=datetime(2026,3,1);s["B2"]=datetime(2026,3,31)
            src=Path(tmp)/"matrix.xlsx";wb.save(src);out=Path(tmp)/"copy";migrate(src,out)
            manifest=json.loads((out/"provenance.json").read_text())
            self.assertEqual(set(manifest["layouts"].values()),{"matrix"})
            self.assertEqual(len(manifest["markers"]),3);self.assertEqual(manifest["markers"][0]["marker"],"✓")
            self.assertEqual(src.read_bytes(),(out/"original.xlsx").read_bytes())
