"""Offline engineering tool. Usage: migrate.py SOURCE EMPTY_OUTPUT_DIRECTORY."""
from datetime import date, datetime, time
from pathlib import Path
from shutil import copyfile
import hashlib, json, re, sys
from openpyxl import load_workbook
from openpyxl.utils import get_column_letter

def migrate(source, out):
    out.mkdir(parents=True, exist_ok=True)
    if any(out.iterdir()):
        raise ValueError("Choose an empty output directory")
    original = out / "original.xlsx"
    copyfile(source, original)
    digest = lambda p: hashlib.sha256(p.read_bytes()).hexdigest()
    assert digest(source) == digest(original)
    # Read only. The package with its original slicers is never re-serialized.
    src = load_workbook(original, read_only=True, data_only=True)
    dst = load_workbook(Path(__file__).resolve().parents[1] / "assets/PTCC_MASTER.xlsx")
    sheet = dst["Tasks"]
    headers = [c.value for c in sheet[1]]
    aliases = "Task_ID Task_Name Description Department Owner Frequency Schedule_Rule Start_Time Due_Time Expected_Output Attachment_Required Allowed_Extensions Priority Active Notes".split()
    src_rows = src["Tasks"].values
    cols = list(next(src_rows))
    indexes = [cols.index(h) if h in cols else cols.index(a) for h,a in zip(headers[:15],aliases)]
    sheet.delete_rows(2,sheet.max_row)
    provenance = {"sha256":digest(original),"definitions":[],"markers":[],"layouts":{}}
    for row in src_rows:
        data = [row[i] for i in indexes]
        if not data[0]: continue
        provenance["definitions"].append(data.copy())
        data.extend([None]*6)
        for vi,zh in ((1,16),(2,17),(9,18)):
            parts = str(data[vi] or "").splitlines()
            if len(parts)==2 and re.search(r"[\u3400-\u9fff]",parts[1]):
                data[vi],data[zh] = parts
        # No shift or validated employee mapping exists in these layouts.
        data[13]="NO"
        sheet.append(data)
    sheet.tables["tblTasks"].ref=f"A1:U{max(2,sheet.max_row)}"
    sheet.tables["tblTasks"].autoFilter.ref=sheet.tables["tblTasks"].ref
    for name in ["Week","Month","Quarter"]:
        if name not in src:continue
        rows=list(src[name].values)
        long=len(rows)>10 and rows[10][0] in ("Ngày","Date") and rows[10][4] in ("Mã công việc","Task_ID")
        matrix=not long and any(isinstance(x,(date,datetime)) for x in rows[3])
        if not (long or matrix):raise ValueError("Unknown register layout "+name)
        provenance["layouts"][name]="long" if long else "matrix"
        if long:
            markers=((r[0],r[4],r[6],i) for i,r in enumerate(rows[11:],12))
        else:
            idcol=next(i for i,v in enumerate(rows[3]) if v in ("Mã công việc","Task_ID"))
            markers=((dt,r[idcol],r[col],i) for i,r in enumerate(rows[4:],5) for col,dt in enumerate(rows[3]) if isinstance(dt,(date,datetime)))
        for dt,task,mark,i in markers:
            if mark in (None,""):continue
            provenance["markers"].append(dict(sheet=name,row=i,date=dt,task=task,marker=mark,shift=None))
            if name not in ("Month","Quarter"):continue
            register=dst[name]
            register.append([None,dt,None,None,None,task,None,None,None,None,mark])
        if name in ("Month","Quarter"):
            register=dst[name]
            register["B1"]=rows[0][1];register["B2"]=rows[1][1]
            tab=register.tables["tbl"+name];tab.ref=f"A4:T{max(5,register.max_row)}";tab.autoFilter.ref=tab.ref
    dst.save(out/"GTM_MASTER.xlsx")
    (out/"provenance.json").write_text(json.dumps(provenance,ensure_ascii=False,default=str,indent=2),encoding="utf-8")
    print(len(provenance["definitions"]),"definitions,",len(provenance["markers"]),"source markers")
if __name__=="__main__":migrate(Path(sys.argv[1]),Path(sys.argv[2]))
