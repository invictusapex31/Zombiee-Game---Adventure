import cv2,numpy as np
im=cv2.imread('/tmp/concept/v2/raw.png')[:900,:1600].astype(np.float32)/255;H,W=im.shape[:2]
def kuwa(im,r):
    k=r+1;S=[]
    for ax in(0,r):
        for ay in(0,r):
            m=cv2.boxFilter(im,-1,(k,k),anchor=(ax,ay));q=cv2.boxFilter(im*im,-1,(k,k),anchor=(ax,ay));S.append((m,np.maximum(q-m*m,0).sum(2)))
    w=np.stack([1/(1e-5+v)**2 for _,v in S]);w/=w.sum(0);return sum(m*w[i][...,None] for i,(m,_) in enumerate(S))
p=kuwa(kuwa(im,2),2);im=im*.42+p*.58
b=cv2.GaussianBlur(np.clip(im-.60,0,1),(0,0),30);im=im+b*.42
im=im+(cv2.GaussianBlur(im,(0,0),14)-im)*.10
l=im.mean(2,keepdims=True);im=np.clip(l+(im-l)*1.12,0,1);im=im*im*(3-2*im)*.35+im*.65
y,x=np.mgrid[0:H,0:W];d=np.hypot((x/W-.5)*1.0,(y/H-.42)*1.05);g=np.clip((d-.28)/.44,0,1);g=(g*g*(3-2*g)*.62)[...,None]
im=im*(1-g)+im*np.array([.46,.22,.20])*g+np.array([.085,.022,.03])*g
f=np.clip((y/H-.66)/.34,0,1)[...,None]**1.5*.55;im=im*(1-f)+(im*np.array([.55,.34,.36])+np.array([.05,.012,.02]))*f
im+=np.random.default_rng(1).normal(0,.005,(H,W))[...,None]
cv2.imwrite('/tmp/concept/v2/ground.jpg',(np.clip(im,0,1)*255).astype(np.uint8),[1,92])
