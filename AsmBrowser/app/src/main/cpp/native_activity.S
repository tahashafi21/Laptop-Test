/* AsmBrowser 0.1: pure AArch64 assembly NativeActivity bootstrap and UI placeholder. */
.text
.p2align 2
.global ANativeActivity_onCreate
.type ANativeActivity_onCreate, %function
ANativeActivity_onCreate:
    stp x29, x30, [sp, #-16]!
    mov x29, sp
    ldr x9, [x0]                       // ANativeActivityCallbacks*
    adrp x10, .Lwindow_created
    add x10, x10, :lo12:.Lwindow_created
    str x10, [x9, #56]                 // onNativeWindowCreated
    adrp x10, .Lwindow_resized
    add x10, x10, :lo12:.Lwindow_resized
    str x10, [x9, #64]                 // onNativeWindowResized
    adrp x10, .Lwindow_redraw
    add x10, x10, :lo12:.Lwindow_redraw
    str x10, [x9, #72]                 // onNativeWindowRedrawNeeded
    adrp x10, .Lwindow_destroyed
    add x10, x10, :lo12:.Lwindow_destroyed
    str x10, [x9, #80]                 // onNativeWindowDestroyed
    ldp x29, x30, [sp], #16
    ret
.size ANativeActivity_onCreate, .-ANativeActivity_onCreate

.p2align 2
.Lwindow_created:
    stp x29, x30, [sp, #-16]!
    stp x19, x20, [sp, #-16]!
    mov x19, x1
    mov x0, x19
    mov w1, wzr
    mov w2, wzr
    mov w3, #1                          // WINDOW_FORMAT_RGBA_8888
    bl ANativeWindow_setBuffersGeometry
    mov x0, x19
    bl .Lrender_window
    ldp x19, x20, [sp], #16
    ldp x29, x30, [sp], #16
    ret

.p2align 2
.Lwindow_resized:
.Lwindow_redraw:
    mov x0, x1
    b .Lrender_window

.p2align 2
.Lwindow_destroyed:
    ret

.p2align 2
.Lrender_window:
    cbz x0, .Lrender_return
    stp x29, x30, [sp, #-64]!
    mov x29, sp
    stp x19, x20, [sp, #16]
    stp x21, x22, [sp, #32]
    stp x23, x24, [sp, #48]
    sub sp, sp, #64                    // ANativeWindow_Buffer
    mov x19, x0
    mov x1, sp
    mov x2, xzr
    bl ANativeWindow_lock
    cmp w0, #0
    b.ne .Lrender_no_unlock
    ldr w20, [sp, #0]                  // width
    ldr w21, [sp, #4]                  // height
    ldr w22, [sp, #8]                  // stride
    ldr x23, [sp, #16]                 // bits

    // Background.
    mov x0, x23
    mov w1, w22
    mov w2, wzr
    mov w3, wzr
    mov w4, w20
    mov w5, w21
    movz w6, #0x170F
    movk w6, #0xFF20, lsl #16
    bl .Ldraw_rect

    // Toolbar.
    mov x0, x23
    mov w1, w22
    mov w2, wzr
    mov w3, wzr
    mov w4, w20
    mov w5, #96
    movz w6, #0x2118
    movk w6, #0xFF2C, lsl #16
    bl .Ldraw_rect

    // Brand mark.
    mov x0, x23
    mov w1, w22
    mov w2, #24
    mov w3, #24
    mov w4, #44
    mov w5, #44
    movz w6, #0xD244
    movk w6, #0xFFA8, lsl #16
    bl .Ldraw_rect

    // Address field.
    cmp w20, #56
    b.ls .Lskip_address
    mov x0, x23
    mov w1, w22
    mov w2, #24
    mov w3, #112
    sub w4, w20, #48
    mov w5, #56
    movz w6, #0x3024
    movk w6, #0xFF3B, lsl #16
    bl .Ldraw_rect
.Lskip_address:

    // Content card and placeholder text bars.
    cmp w20, #220
    b.ls .Lskip_card
    mov x0, x23
    mov w1, w22
    mov w2, #24
    mov w3, #208
    sub w4, w20, #48
    mov w5, #196
    movz w6, #0x2B22
    movk w6, #0xFF35, lsl #16
    bl .Ldraw_rect

    mov x0, x23
    mov w1, w22
    mov w2, #42
    mov w3, #236
    sub w4, w20, #120
    mov w5, #10
    movz w6, #0x5147
    movk w6, #0xFF5B, lsl #16
    bl .Ldraw_rect

    mov x0, x23
    mov w1, w22
    mov w2, #42
    mov w3, #264
    sub w4, w20, #168
    mov w5, #7
    movz w6, #0x5147
    movk w6, #0xFF5B, lsl #16
    bl .Ldraw_rect

    mov x0, x23
    mov w1, w22
    mov w2, #42
    mov w3, #284
    sub w4, w20, #208
    mov w5, #7
    movz w6, #0x5147
    movk w6, #0xFF5B, lsl #16
    bl .Ldraw_rect
.Lskip_card:

    // Bottom navigation strip and three indicators.
    mov x0, x23
    mov w1, w22
    mov w2, wzr
    sub w3, w21, #84
    mov w4, w20
    mov w5, #84
    movz w6, #0x2118
    movk w6, #0xFF2C, lsl #16
    bl .Ldraw_rect

    mov x0, x23
    mov w1, w22
    mov w2, #52
    sub w3, w21, #54
    mov w4, #34
    mov w5, #6
    movz w6, #0xD244
    movk w6, #0xFFA8, lsl #16
    bl .Ldraw_rect

    mov x0, x23
    mov w1, w22
    lsr w2, w20, #1
    sub w2, w2, #17
    sub w3, w21, #54
    mov w4, #34
    mov w5, #6
    movz w6, #0x5147
    movk w6, #0xFF5B, lsl #16
    bl .Ldraw_rect

    mov x0, x23
    mov w1, w22
    sub w2, w20, #86
    sub w3, w21, #54
    mov w4, #34
    mov w5, #6
    movz w6, #0x5147
    movk w6, #0xFF5B, lsl #16
    bl .Ldraw_rect

    mov x0, x19
    bl ANativeWindow_unlockAndPost
.Lrender_no_unlock:
    add sp, sp, #64
    ldp x23, x24, [sp, #48]
    ldp x21, x22, [sp, #32]
    ldp x19, x20, [sp, #16]
    ldp x29, x30, [sp], #64
.Lrender_return:
    ret

// draw_rect(bits, stride, x, y, width, height, rgba)
.p2align 2
.Ldraw_rect:
    cbz w4, .Ldraw_rect_done
    cbz w5, .Ldraw_rect_done
    uxtw x9, w1
    uxtw x10, w2
    uxtw x11, w3
    mul x8, x11, x9
    add x8, x8, x10
    lsl x8, x8, #2
    add x8, x0, x8
    mov w15, w5
.Lrect_row:
    mov x16, x8
    mov w17, w4
.Lrect_col:
    str w6, [x16], #4
    subs w17, w17, #1
    b.ne .Lrect_col
    add x8, x8, x9, lsl #2
    subs w15, w15, #1
    b.ne .Lrect_row
.Ldraw_rect_done:
    ret

.section .note.GNU-stack,"",%progbits
