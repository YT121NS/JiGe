import cv2,numpy as np
rng=np.random.default_rng(44)
y,x=np.mgrid[:216,:348].astype('float32')
def noise(h,w):
 return cv2.resize(rng.normal(size=(h,w)),(348,216),interpolation=2)
def save(n,a):
 cv2.imwrite(n+'.png',np.clip(a[:,:,::-1],0,255).astype('uint8'))
q=y+4*np.sin(x/72+y/23)+noise(9,4)*1.1
z=3*noise(180,5)+5*noise(42,3)+noise(216,348)*2+3*np.sin(q*.81)+3*np.sin(q*.4)-10*(.5+.5*np.cos(q*1.58))**8
for cx,cy in [(65,182),(283,18)]:
 d=np.hypot((x-cx)*.31,(y-cy))
 z+=np.exp(-d/15)*(-22*np.cos(d*1.2)-12)
z+=11-y*.1
save('oak',np.array([225,180,125])+z[...,None]*[.72,1,1.14])
c=np.zeros((216,348,3))+[235,247,247]
for i,tint in enumerate([[199,224,229],[164,202,216],[108,165,190],[60,124,162]]):
 h=145+22*i+27*np.sin(x/65+i)+10*np.sin(x/23+i*3)+np.interp(x,np.arange(0,350,3),rng.normal(0,2,117))
 a=np.clip((y-h)*.6,0,1)*np.exp(-np.maximum(y-h,0)/41)
 c+=(np.array(tint)-c)*a[...,None]
save('ink',c+noise(216,348)[...,None]*1.3)
