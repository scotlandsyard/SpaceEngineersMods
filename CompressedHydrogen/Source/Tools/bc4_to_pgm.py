"""Preview helper for build_models.sh. Decode the top mip level of a BC4 (DXGI 80) DDS file to an 8-bit grayscale PGM."""
import sys, struct
src, dst = sys.argv[1], sys.argv[2]
d = open(src, 'rb').read()
h, w = struct.unpack_from('<II', d, 12)
off = 148  # DDS header + DX10 header
img = bytearray(w * h)
bw = w // 4
for by in range(h // 4):
    for bx in range(bw):
        o = off + (by * bw + bx) * 8
        a0, a1 = d[o], d[o + 1]
        bits = int.from_bytes(d[o + 2:o + 8], 'little')
        if a0 > a1:
            pal = [a0, a1] + [((7 - i) * a0 + i * a1) // 7 for i in range(1, 7)]
        else:
            pal = [a0, a1] + [((5 - i) * a0 + i * a1) // 5 for i in range(1, 5)] + [0, 255]
        for p in range(16):
            v = pal[(bits >> (3 * p)) & 7]
            img[(by * 4 + p // 4) * w + bx * 4 + p % 4] = v
open(dst, 'wb').write(b'P5 %d %d 255\n' % (w, h) + bytes(img))
