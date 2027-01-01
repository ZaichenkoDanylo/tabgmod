// compile <file.hlsl> <entry> <profile> <out>: runs Microsoft's d3dcompiler_47.dll (works under wine)
#include <windows.h>
#include <stdio.h>
#include <d3dcompiler.h>
int main(int c,char**v){ HMODULE h=LoadLibraryA("d3dcompiler_47.dll"); if(!h){puts("no dll");return 2;}
 pD3DCompile comp=(pD3DCompile)GetProcAddress(h,"D3DCompile");
 FILE*f=fopen(v[1],"rb");static char b[1<<20];int n=fread(b,1,sizeof b,f);fclose(f);ID3DBlob*o=0,*e=0;
 HRESULT r=comp(b,n,"snow",0,0,v[2],v[3],D3DCOMPILE_OPTIMIZATION_LEVEL3|D3DCOMPILE_ENABLE_BACKWARDS_COMPATIBILITY,0,&o,&e);
 if(e)printf("%s\n",(char*)e->lpVtbl->GetBufferPointer(e)); if(FAILED(r))return 1;
 HRESULT (WINAPI*strip)(LPCVOID,SIZE_T,UINT,ID3DBlob**)=(void*)GetProcAddress(h,"D3DStripShader");
 if(strip){ID3DBlob*q=0; if(SUCCEEDED(strip(o->lpVtbl->GetBufferPointer(o),o->lpVtbl->GetBufferSize(o),7,&q)))o=q;}
 f=fopen(v[4],"wb");fwrite(o->lpVtbl->GetBufferPointer(o),1,o->lpVtbl->GetBufferSize(o),f);fclose(f);return 0;}
