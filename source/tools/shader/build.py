#!/usr/bin/env python3
"""Packs Client/Shader/Snow.hlsl into snow.bundle, an asset bundle Unity 2021.3.45f2 opens.

The game has no snow shader and a Unity Editor is not needed for one: a shader in a
bundle is a description of its states plus the compiled Direct3D 11 programs, and this
writes both.

    build.py <compile.exe> <folder with d3dcompiler_47.dll>      (pip install UnityPy)
"""
import os, struct, subprocess, sys, tempfile
from UnityPy.helpers import Tpk, TypeTreeHelper
from UnityPy.streams import EndianBinaryWriter
import lz4.block

HERE = os.path.dirname(os.path.abspath(__file__))
SRC = os.path.join(HERE, '../../mod/Client/Shader/Snow.hlsl')
OUT = os.path.join(HERE, '../../mod/Client/Shader/snow.bundle')
UNITY = '2021.3.45f2'
VER = 0x0c0a75ba
VECTORS = ['_SnowRay0', '_SnowRay1', '_SnowRay2', '_SnowRay3', '_SnowEye', '_SnowMap', '_SnowRange',
           '_SnowColor', '_SnowShade', '_SnowAmbient']
TEXTURES = ['_CameraDepthTexture', '_SnowNormals', '_SnowTop', '_SnowNoise']


def compiled(exe, dll, entry, profile):
    out = tempfile.mktemp('.dxbc')
    env = dict(os.environ, WINEDEBUG='-all', WINEDLLOVERRIDES='d3dcompiler_47=n;mscoree,mshtml=',
               WINEPATH='Z:' + os.path.abspath(dll))
    subprocess.run(['wine', exe, 'Z:' + os.path.abspath(SRC), entry, profile, 'Z:' + out], check=True, env=env)
    return open(out, 'rb').read()


def ints(*a): return struct.pack('<%di' % len(a), *a)
def text(s):
    b = s.encode(); return ints(len(b)) + b + b'\0' * (-len(b) % 4)


def params(vectors):
    """constants of a program: the nameless group first, then $Globals, then what is bound where"""
    b = struct.pack('<I', VER) + ints(2 if vectors else 1, 0, 0, 0, 0)
    if vectors:
        b += text('$Globals') + ints(16 * len(vectors), len(vectors))
        for i, v in enumerate(vectors): b += text(v) + ints(0, 1, 4, 0, 0, 16 * i)
        b += ints(0) + ints(1) + text('$Globals') + ints(1, 0, 0)
    else: b += ints(0)
    return b


def program(kind, code, textures, buffers, channels):
    head = bytes([2, textures, buffers, textures, 0, 0]) + b'\0' * 32
    body = head + code
    b = struct.pack('<I', VER) + ints(kind, 1, 0, 0, 1, 0, len(body)) + body + b'\0' * (-len(body) % 4)
    return b + (ints(0x11, 2, 0, 0, 4, 5) if channels else ints(0, 0))


def blob(parts):
    at = 4 + 12 * len(parts); head = ints(len(parts)); data = b''
    for p in parts:
        head += ints(at + len(data), len(p), 0); data += p
    return head + data


def val(v, name='<noninit>'): return {'val': float(v), 'name': name}


def blend(src, dst, srcA, dstA, mask=15):
    return {'srcBlend': val(src), 'destBlend': val(dst), 'srcBlendAlpha': val(srcA), 'destBlendAlpha': val(dstA),
            'blendOp': val(0), 'blendOpAlpha': val(0), 'colMask': val(mask)}


def empty(): return {'m_VectorParams': [], 'm_MatrixParams': [], 'm_TextureParams': [], 'm_BufferParams': [],
                     'm_ConstantBuffers': [], 'm_ConstantBufferBindings': [], 'm_UAVParams': [], 'm_Samplers': []}


def prog(sub=None, par=None, common=None):
    return {'m_SubPrograms': [], 'm_PlayerSubPrograms': [[], [], [], sub] if sub else [],
            'm_ParameterBlobIndices': [[], [], [], par] if sub else [], 'm_CommonParameters': common or empty()}


def shader(vs, ps):
    parts = [params([]), program(15, vs, 0, 0, True), params(VECTORS), program(17, ps, len(TEXTURES), 1, False)]
    raw = blob(parts)
    packed = lz4.block.compress(raw, mode='high_compression', store_size=False)
    stencil = {'pass': val(0), 'fail': val(0), 'zFail': val(0), 'comp': val(8)}
    # unity's own numbers: 0 zero, 1 one, 5 source alpha, 10 one minus source alpha
    state = {'m_Name': 'SNOW', 'rtSeparateBlend': True,
             'rtBlend0': blend(5, 10, 0, 1), 'rtBlend1': blend(5, 10, 0, 10), 'rtBlend2': blend(5, 10, 0, 1),
             'rtBlend3': blend(5, 10, 0, 1),
             **{'rtBlend%d' % i: blend(1, 0, 1, 0) for i in range(4, 8)},
             'zClip': val(1), 'zTest': val(8), 'zWrite': val(0), 'culling': val(0), 'conservative': val(0),
             'offsetFactor': val(0), 'offsetUnits': val(0), 'alphaToMask': val(0),
             'stencilOp': stencil, 'stencilOpFront': stencil, 'stencilOpBack': stencil,
             'stencilReadMask': val(255), 'stencilWriteMask': val(255), 'stencilRef': val(0),
             'fogStart': val(0, 'unity_FogStart'), 'fogEnd': val(0, 'unity_FogEnd'), 'fogDensity': val(0, 'unity_FogDensity'),
             'fogColor': {**{c: val(0) for c in 'xyzw'}, 'name': 'unity_FogColor'},
             'fogMode': -1, 'gpuProgramID': 4801, 'm_Tags': {'tags': []}, 'm_LOD': 0, 'lighting': False}
    common = empty()
    common['m_TextureParams'] = [{'m_NameIndex': i, 'm_Index': i, 'm_SamplerIndex': i, 'm_MultiSampled': False, 'm_Dim': 2}
                                 for i in range(len(TEXTURES))]
    one = {'m_BlobIndex': 1, 'm_KeywordIndices': [], 'm_ShaderRequirements': 2091, 'm_GpuProgramType': 15}
    two = {'m_BlobIndex': 3, 'm_KeywordIndices': [], 'm_ShaderRequirements': 2091, 'm_GpuProgramType': 17}
    one['m_ShaderRequirements'] = two['m_ShaderRequirements'] = 33
    pas = {'m_EditorDataHash': [{'bytes[%d]' % i: (i * 37 + 11) % 256 for i in range(16)}], 'm_Platforms': [4],
           'm_NameIndices': [[t, i] for i, t in enumerate(TEXTURES)], 'm_Type': 0, 'm_State': state, 'm_ProgramMask': 6,
           'progVertex': prog([one], [0]), 'progFragment': prog([two], [2], common),
           'progGeometry': prog(), 'progHull': prog(), 'progDomain': prog(), 'progRayTracing': prog(),
           'm_HasInstancingVariant': False, 'm_HasProceduralInstancingVariant': False, 'm_UseName': '', 'm_Name': '',
           'm_TextureName': '', 'm_Tags': {'tags': []}, 'm_SerializedKeywordStateMask': []}
    prop = lambda n, t, d: {'m_Name': n, 'm_Description': '', 'm_Attributes': [], 'm_Type': t, 'm_Flags': 0,
                            'm_DefValue[0]': 0.0, 'm_DefValue[1]': 0.0, 'm_DefValue[2]': 0.0, 'm_DefValue[3]': 0.0,
                            'm_DefTexture': {'m_DefaultName': d, 'm_TexDim': 2 if t == 4 else 1}}
    return {'m_Name': '', 'm_ParsedForm': {
                'm_PropInfo': {'m_Props': [prop('_SnowNoise', 4, 'gray')]},
                'm_SubShaders': [{'m_Passes': [pas], 'm_Tags': {'tags': []}, 'm_LOD': 0}],
                'm_KeywordNames': [], 'm_KeywordFlags': [], 'm_Name': 'HungerGames/Snow', 'm_CustomEditorName': '',
                'm_FallbackName': '', 'm_Dependencies': [], 'm_CustomEditorForRenderPipelines': [],
                'm_DisableNoSubshadersMessage': False},
            'platforms': [4], 'offsets': [[0]], 'compressedLengths': [[len(packed)]], 'decompressedLengths': [[len(raw)]],
            'compressedBlob': packed, 'stageCounts': [2], 'm_Dependencies': [], 'm_NonModifiableTextures': [],
            'm_ShaderIsBaked': True}


def serialized(objects):
    """a serialized file, format 22, with the type trees written out"""
    meta = UNITY.encode() + b'\0' + struct.pack('<iBi', 19, 1, len(objects))
    data = b''; table = b''
    for i, (pid, cls, tree, hash_) in enumerate(objects):
        node = Tpk.get_typetree_node(cls, (2021, 3, 45, 2))
        nodes, strings = b'', b''
        seen = {}
        def put(s):
            nonlocal strings
            if s not in seen: seen[s] = len(strings); strings += s.encode() + b'\0'
            return seen[s]
        flat = list(node.traverse())
        for k, n in enumerate(flat):
            nodes += struct.pack('<HBBIIiiiQ', n.m_Version, n.m_Level, 1 if n.m_Type == 'Array' else 0,
                                 put(n.m_Type), put(n.m_Name), n.m_ByteSize, k, n.m_MetaFlag or 0, 0)
        meta += struct.pack('<iBh', cls, 0, -1) + hash_ + struct.pack('<ii', len(flat), len(strings)) + nodes + strings + struct.pack('<i', 0)
        w = EndianBinaryWriter(endian='<'); TypeTreeHelper.write_typetree(tree, node, w); body = w.bytes
        data += b'\0' * (-len(data) % 16)
        table += struct.pack('<qqIi', pid, len(data), len(body), i); data += body
    meta += struct.pack('<i', len(objects))
    meta += b'\0' * (-(48 + len(meta)) % 4) + table + struct.pack('<iii', 0, 0, 0) + b'\0'
    start = (48 + len(meta) + 15) // 16 * 16
    head = struct.pack('>IIII', 0, 0, 22, 0) + b'\0' * 4 + struct.pack('>IQQQ', len(meta), start + len(data), start, 0)
    assert len(head) == 48
    return (head + meta).ljust(start, b'\0') + data


def bundle(name, file):
    info = b'\0' * 16 + struct.pack('>i', 1) + struct.pack('>IIH', len(file), len(file), 0)
    info += struct.pack('>i', 1) + struct.pack('>qqI', 0, len(file), 4) + name.encode() + b'\0'
    def build(total):
        h = b'UnityFS\0' + struct.pack('>I', 8) + b'5.x.x\0' + UNITY.encode() + b'\0' + struct.pack('>qIII', total, len(info), len(info), 0x240)
        h += b'\0' * (-len(h) % 16) + info
        return h + b'\0' * (-len(h) % 16) + file
    return build(len(build(0)))


def main():
    exe, dll = sys.argv[1:3]
    vs, ps = compiled(exe, dll, 'vert', 'vs_5_0'), compiled(exe, dll, 'frag', 'ps_5_0')
    ref = {'m_FileID': 0, 'm_PathID': 2}
    asset = {'preloadIndex': 0, 'preloadSize': 1, 'asset': ref}
    pack = {'m_Name': 'hungergames.snow', 'm_PreloadTable': [ref], 'm_Container': [('assets/snow.shader', asset)],
            'm_MainAsset': {'preloadIndex': 0, 'preloadSize': 0, 'asset': {'m_FileID': 0, 'm_PathID': 0}},
            'm_RuntimeCompatibility': 1, 'm_AssetBundleName': 'hungergames.snow', 'm_Dependencies': [],
            'm_IsStreamedSceneAssetBundle': False, 'm_ExplicitDataLayout': 0, 'm_PathFlags': 7, 'm_SceneHashes': []}
    file = serialized([(1, 142, pack, b'\1' * 16), (2, 48, shader(vs, ps), bytes.fromhex('f0c184272a05e54447e36366ec4876a6'))])
    open(OUT, 'wb').write(bundle('CAB-hungergames-snow', file))
    print('snow.bundle', os.path.getsize(OUT), 'bytes; programs', len(vs), len(ps))


main()
