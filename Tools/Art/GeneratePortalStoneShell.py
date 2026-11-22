"""Partition the original StrangeStone into stable textured shell fragments."""
from pathlib import Path
import argparse
import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
ART = ROOT / 'Content/Items/Mission/Zero'
DEST = ROOT / 'Assets/Textures/Procedural/PortalStoneShell.png'
SEEDS = np.array([(7, 5), (15, 6), (4, 12), (17, 14), (5, 23), (16, 25),
                  (10, 33), (9, 12), (15, 19), (8, 25), (13, 30), (11, 19)], dtype=float)

def bake():
    stone = np.asarray(Image.open(ART / 'StrangeStone.png').convert('RGBA'))
    yy, xx = np.mgrid[:40, :24]
    distance = (xx[:,:,None]-SEEDS[:,0])**2+(yy[:,:,None]-SEEDS[:,1])**2
    fragment = distance.argmin(axis=2)
    # Opaque numeric map: piece index R, boundary distance G; alpha is never data.
    edge = np.zeros((40,24), bool)
    edge[1:] |= fragment[1:] != fragment[:-1];edge[:-1] |= fragment[1:] != fragment[:-1]
    edge[:,1:] |= fragment[:,1:] != fragment[:,:-1];edge[:,:-1] |= fragment[:,1:] != fragment[:,:-1]
    result = np.zeros((40,24,4),dtype=np.uint8)
    result[:,:,0] = np.rint((fragment+.5)/12*255).astype(np.uint8)
    result[:,:,1] = edge*255;result[:,:,3]=255
    assert len(np.unique(fragment[stone[:,:,3]>0]))==12
    return Image.fromarray(result)

if __name__=='__main__':
    parser=argparse.ArgumentParser();parser.add_argument('--check',action='store_true');args=parser.parse_args()
    image=bake()
    if args.check: assert np.array_equal(np.asarray(image),np.asarray(Image.open(DEST))), 'Stale stone shell partition'
    else: image.save(DEST)
    print(('Checked' if args.check else 'Baked')+' 12 original-texture shell fragments')
