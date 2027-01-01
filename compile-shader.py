import ctypes,sys
d=ctypes.WinDLL('d3dcompiler_47');s=open(sys.argv[1],'rb').read();c=ctypes.c_void_p();e=ctypes.c_void_p()
r=d.D3DCompile(s,ctypes.c_size_t(len(s)),b'v',None,None,b'main',b'ps_3_0',0x8000,0,ctypes.byref(c),ctypes.byref(e))
def blob(p):
    v=ctypes.cast(ctypes.cast(p,ctypes.POINTER(ctypes.c_void_p))[0],ctypes.POINTER(ctypes.c_void_p))
    a=ctypes.WINFUNCTYPE(ctypes.c_void_p,ctypes.c_void_p)(v[3])(p);n=ctypes.WINFUNCTYPE(ctypes.c_size_t,ctypes.c_void_p)(v[4])(p);return ctypes.string_at(a,n)
if e: print(blob(e).decode())
if r&0x80000000: sys.exit(1)
b=blob(c);open(sys.argv[2],'wb').write(b);print('ok',len(b))
