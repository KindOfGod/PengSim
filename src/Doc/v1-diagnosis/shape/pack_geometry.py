"""Pack the logged fields needed for independent geometry replay, preserving run folders."""
import csv
import io
import sys
import zipfile
from pathlib import Path

root=Path(sys.argv[1])
columns=['step','env_wind_speed','env_wind_dir','env_temp','peng_id','peng_pos_r','peng_pos_q','neighbors']
paths=sorted(root.glob('*/*/*/logs/csv/*.csv'))
if len(paths)!=50:
    raise ValueError(f'Expected 50 source logs, found {len(paths)}')
with zipfile.ZipFile(sys.argv[2],'w',compression=zipfile.ZIP_DEFLATED,compresslevel=7) as dest:
    for path in paths:
        # Fixed member timestamps make the compact archive byte-reproducible for identical logs.
        info=zipfile.ZipInfo(str(path.relative_to(root).parent/'frames.csv').replace('\\','/'))
        info.compress_type=zipfile.ZIP_DEFLATED
        out=io.StringIO(newline='')
        with path.open(encoding='utf-8-sig',newline='') as stream:
            rows=csv.DictReader(stream)
            writer=csv.DictWriter(out,columns,extrasaction='ignore',lineterminator='\n')
            writer.writeheader(); writer.writerows(rows)
        dest.writestr(info,out.getvalue().encode('utf-8'),compresslevel=7)
