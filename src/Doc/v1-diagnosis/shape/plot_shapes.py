"""Plot a seed-101 example selected by median group size, without selection on shape."""
import argparse
import math
import statistics
from pathlib import Path

import matplotlib
matplotlib.use('Agg')
import matplotlib.pyplot as plt
from matplotlib.collections import PolyCollection
from matplotlib.lines import Line2D
from matplotlib.patches import Patch

from shape_metrics import components, geometry, physical, read_run, WINDS


def select(logs,p,wind):
    bearing=150 if wind=='calm' else int(wind)
    _,data=read_run(next((logs/p/wind/'101'/'logs'/'csv').glob('*.csv')),bearing,0 if wind=='calm' else 7.1)
    occupied={(q,r) for q,r,n in data.values() if n>=3}
    ids={(q,r):i for i,(q,r,_) in data.items()}
    groups=[g for g in components(occupied) if len(g)>=20]
    median=statistics.median(map(len,groups))
    sample=min(groups,key=lambda g:(abs(len(g)-median), min(ids[x] for x in g)))
    absolute=[physical(q,r) for q,r in sample]
    x=statistics.mean(p[0] for p in absolute); y=statistics.mean(p[1] for p in absolute)
    points=[(a-x,b-y) for a,b in absolute]
    g=geometry(points,None if wind=='calm' else bearing)
    return points,g


def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('logs',type=Path);parser.add_argument('output',type=Path)
    args=parser.parse_args()
    plt.rcParams.update({'font.size':10,'font.family':'DejaVu Sans'})
    fig,axes=plt.subplots(2,5,figsize=(14,6.8),dpi=170)
    fig.subplots_adjust(left=.075,right=.975,bottom=.17,top=.80,wspace=.10,hspace=.32)
    fig.text(.055,.949,'What wind alignment looks like in the simulated groups',size=19,weight='bold',color='#173344')
    fig.text(.055,.898,'Seed 101 · minute 120 · one median-sized dense group per panel · north up, east right',
             size=12,color='#4e6570')
    for row,policy in enumerate(('baseline','candidate')):
        choices=[select(args.logs,policy,w) for w in WINDS]
        limit=max(max(max(abs(x),abs(y)) for x,y in points) for points,_ in choices)+2
        scale=2 if row==0 else 5
        for col,(w,(points,g)) in enumerate(zip(WINDS,choices)):
            ax=axes[row,col]; ax.set_aspect('equal'); ax.set_xlim(-limit,limit);ax.set_ylim(-limit,limit)
            ax.set_facecolor('#f5f8f8'); ax.set_xticks([]);ax.set_yticks([])
            for spine in ax.spines.values():spine.set_color('#ccd9db')
            verts=[[(x+math.cos(math.radians(a))/math.sqrt(3),y+math.sin(math.radians(a))/math.sqrt(3))
                    for a in range(30,390,60)] for x,y in points]
            ax.add_collection(PolyCollection(verts,facecolors='#326e73',edgecolors='#f5fbfb',linewidths=.35))
            if g['aspect_ratio'] >=1.2:
                theta=math.radians(g['major_axis_bearing_deg']); u,v=math.sin(theta),math.cos(theta)
                length=1.5*math.sqrt(g['pca_major_variance'])
                ax.plot([-length*u,length*u],[-length*v,length*v],color='#ef9644',lw=2.2,solid_capstyle='round')
            if row==0:ax.set_title('Calm' if w=='calm' else f'Wind from {w}°',color='#173344',size=12,pad=8,weight='bold')
            if w!='calm':
                theta=math.radians(int(w)); u,v=-math.sin(theta),-math.cos(theta)
                ax.annotate('',xy=(.16+.07*u,.84+.07*v),xytext=(.16-.07*u,.84-.07*v),
                            xycoords='axes fraction',arrowprops=dict(arrowstyle='-|>',lw=1.8,color='#255f9a',mutation_scale=12))
            ax.text(.5,-.05,f"{len(points)} birds   ·   aspect {g['aspect_ratio']:.2f}",transform=ax.transAxes,
                    ha='center',va='top',size=9,color='#314955')
            if col==4:
                anchor=(-.87*limit,-.86*limit)
                ax.plot([anchor[0],anchor[0]+scale],[anchor[1]]*2,color='#29404c',lw=2)
                ax.text(anchor[0],anchor[1]+.06*limit,f'{scale} cells',size=7,color='#29404c',va='bottom')
        pos=axes[row,0].get_position()
        fig.text(.037,pos.y0+pos.height/2,'Original' if row==0 else 'Guarded search',
                 ha='center',va='center',rotation=90,color='#173344',size=12,weight='bold')
    handles=[Patch(color='#326e73',label='Occupied dense cells'),Line2D([],[],color='#ef9644',lw=2.2,label='Major axis if aspect ≥ 1.2'),
             Line2D([],[],color='#255f9a',marker='>',lw=1.6,label='Direction the wind blows')]
    fig.legend(handles=handles,loc='lower center',bbox_to_anchor=(.5,.072),frameon=False,ncol=3,fontsize=10)
    fig.text(.055,.027,'Panels use equal spatial scale within each row. Group selection uses only size, with penguin ID breaking ties. Different wind runs can select different groups.',
             color='#4e6570',size=9)
    fig.savefig(args.output,dpi=170,facecolor='white')
    plt.close(fig)


if __name__=='__main__':main()
