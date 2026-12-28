.text
.align 2
.global asm_calculate
.type asm_calculate, %function

// AArch64 ABI: a=d0, b=d1, op=w0; return value=d0.
// op: 0 add, 1 subtract, 2 multiply, 3 divide.
asm_calculate:
    cmp     w0, #0
    b.eq    .Ladd
    cmp     w0, #1
    b.eq    .Lsub
    cmp     w0, #2
    b.eq    .Lmul
    cmp     w0, #3
    b.eq    .Ldiv
    fmov    d0, #0.0
    ret
.Ladd:
    fadd    d0, d0, d1
    ret
.Lsub:
    fsub    d0, d0, d1
    ret
.Lmul:
    fmul    d0, d0, d1
    ret
.Ldiv:
    fdiv    d0, d0, d1
    ret
.size asm_calculate, .-asm_calculate
