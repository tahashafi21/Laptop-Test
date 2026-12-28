/* AsmBrowser 0.2: AArch64-only NativeActivity shell with touch controls. */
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
    adrp x10, .Linput_queue_created
    add x10, x10, :lo12:.Linput_queue_created
    str x10, [x9, #88]                 // onInputQueueCreated
    adrp x10, .Linput_queue_destroyed
    add x10, x10, :lo12:.Linput_queue_destroyed
    str x10, [x9, #96]                 // onInputQueueDestroyed
    ldp x29, x30, [sp], #16
    ret
.size ANativeActivity_onCreate, .-ANativeActivity_onCreate

.p2align 2
.Lwindow_created:
    stp x29, x30, [sp, #-32]!
    stp x19, x20, [sp, #16]
    mov x19, x1
    adrp x9, .Lg_window
    add x9, x9, :lo12:.Lg_window
    str x19, [x9]
    mov x0, x19
    mov w1, wzr
    mov w2, wzr
    mov w3, #1                          // WINDOW_FORMAT_RGBA_8888
    bl ANativeWindow_setBuffersGeometry
    mov x0, x19
    bl .Lrender_window
    ldp x19, x20, [sp, #16]
    ldp x29, x30, [sp], #32
    ret

.p2align 2
.Lwindow_resized:
.Lwindow_redraw:
    mov x0, x1
    b .Lrender_window

.p2align 2
.Lwindow_destroyed:
    adrp x9, .Lg_window
    str xzr, [x9, :lo12:.Lg_window]
    ret

/* Attach to the Looper already prepared for the NativeActivity main thread. */
.p2align 2
.Linput_queue_created:
    stp x29, x30, [sp, #-32]!
    stp x19, x20, [sp, #16]
    mov x19, x0                       // ANativeActivity*
    mov x20, x1                       // AInputQueue*
    adrp x9, .Lg_queue
    str x20, [x9, :lo12:.Lg_queue]
    bl ALooper_forThread             // NativeActivity has no public looper field
    cbz x0, .Linput_attach_failed
    mov x1, x0
    mov x0, x20
    mov w2, #1                        // looper ident
    adrp x3, .Linput_callback
    add x3, x3, :lo12:.Linput_callback
    mov x4, xzr
    bl AInputQueue_attachLooper
    cmp w0, #0
    b.eq .Linput_attach_done
.Linput_attach_failed:
    adrp x9, .Lg_queue
    str xzr, [x9, :lo12:.Lg_queue]
.Linput_attach_done:
    ldp x19, x20, [sp, #16]
    ldp x29, x30, [sp], #32
    ret

.p2align 2
.Linput_queue_destroyed:
    stp x29, x30, [sp, #-32]!
    stp x19, x20, [sp, #16]
    mov x20, x1
    adrp x9, .Lg_queue
    ldr x19, [x9, :lo12:.Lg_queue]
    cmp x19, x20
    b.ne .Linput_destroy_done
    mov x0, x20
    bl AInputQueue_detachLooper
    adrp x9, .Lg_queue
    str xzr, [x9, :lo12:.Lg_queue]
.Linput_destroy_done:
    ldp x19, x20, [sp, #16]
    ldp x29, x30, [sp], #32
    ret

/* ALooper callback: drain all queued events and handle ACTION_UP taps. */
.p2align 2
.Linput_callback:
    stp x29, x30, [sp, #-64]!
    mov x29, sp
    stp x19, x20, [sp, #16]
    stp x21, x22, [sp, #32]
    stp x23, x24, [sp, #48]
    adrp x9, .Lg_queue
    ldr x19, [x9, :lo12:.Lg_queue]
    cbz x19, .Linput_callback_done

.Linput_event_loop:
    sub sp, sp, #16
    mov x0, x19
    mov x1, sp
    bl AInputQueue_getEvent
    cmp w0, #0
    b.lt .Linput_queue_empty
    ldr x20, [sp]
    add sp, sp, #16

    mov x0, x19
    mov x1, x20
    bl AInputQueue_preDispatchEvent
    cmp w0, #0
    b.ne .Linput_event_loop

    mov x0, x20
    bl AInputEvent_getType
    cmp w0, #2                         // AINPUT_EVENT_TYPE_MOTION
    b.ne .Linput_finish_event

    mov x0, x20
    bl AMotionEvent_getAction
    and w0, w0, #0xff                  // AMOTION_EVENT_ACTION_MASK
    cmp w0, #1                         // AMOTION_EVENT_ACTION_UP
    b.ne .Linput_finish_event

    mov x0, x20
    mov w1, wzr
    bl AMotionEvent_getX
    fcvtzs w21, s0
    mov x0, x20
    mov w1, wzr
    bl AMotionEvent_getY
    fcvtzs w22, s0
    mov w0, w21
    mov w1, w22
    bl .Lhandle_touch

.Linput_finish_event:
    mov x0, x19
    mov x1, x20
    mov w2, #1
    bl AInputQueue_finishEvent
    b .Linput_event_loop

.Linput_queue_empty:
    add sp, sp, #16
.Linput_callback_done:
    mov w0, #1                         // keep callback registered
    ldp x23, x24, [sp, #48]
    ldp x21, x22, [sp, #32]
    ldp x19, x20, [sp, #16]
    ldp x29, x30, [sp], #64
    ret

/* x0=x, x1=y. Mode 1 selects URL; 2/3/4 select nav controls; 5 selects page. */
.p2align 2
.Lhandle_touch:
    stp x29, x30, [sp, #-32]!
    stp x19, x20, [sp, #16]
    mov w19, w0
    mov w20, w1
    adrp x9, .Lg_height
    ldr w10, [x9, :lo12:.Lg_height]
    cmp w20, #112
    b.lt .Ltouch_check_bottom
    cmp w20, #168
    b.le .Ltouch_url
.Ltouch_check_bottom:
    sub w11, w10, #84
    cmp w20, w11
    b.ge .Ltouch_bottom
    cmp w20, #208
    b.lt .Ltouch_done
    cmp w20, #404
    b.gt .Ltouch_done
    mov w12, #5
    b .Ltouch_store
.Ltouch_url:
    mov w12, #1
    b .Ltouch_store
.Ltouch_bottom:
    adrp x9, .Lg_width
    ldr w10, [x9, :lo12:.Lg_width]
    mov w11, #3
    udiv w11, w10, w11
    cmp w19, w11
    b.lt .Ltouch_back
    lsl w13, w11, #1
    cmp w19, w13
    b.lt .Ltouch_refresh
    mov w12, #4
    b .Ltouch_store
.Ltouch_back:
    mov w12, #2
    b .Ltouch_store
.Ltouch_refresh:
    mov w12, #3
.Ltouch_store:
    adrp x9, .Lg_mode
    str w12, [x9, :lo12:.Lg_mode]
    adrp x9, .Lg_window
    ldr x0, [x9, :lo12:.Lg_window]
    bl .Lrender_window
.Ltouch_done:
    ldp x19, x20, [sp, #16]
    ldp x29, x30, [sp], #32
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
    adrp x9, .Lg_width
    str w20, [x9, :lo12:.Lg_width]
    adrp x9, .Lg_height
    str w21, [x9, :lo12:.Lg_height]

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

    // Address field; selecting it draws a visible accent outline and caret.
    mov x0, x23
    mov w1, w22
    mov w2, #24
    mov w3, #112
    sub w4, w20, #48
    mov w5, #56
    movz w6, #0x3024
    movk w6, #0xFF3B, lsl #16
    bl .Ldraw_rect
    adrp x9, .Lg_mode
    ldr w9, [x9, :lo12:.Lg_mode]
    cmp w9, #1
    b.ne .Laddress_not_selected
    mov x0, x23
    mov w1, w22
    mov w2, #24
    mov w3, #112
    sub w4, w20, #48
    mov w5, #3
    movz w6, #0xD244
    movk w6, #0xFFA8, lsl #16
    bl .Ldraw_rect
    mov x0, x23
    mov w1, w22
    mov w2, #24
    mov w3, #165
    sub w4, w20, #48
    mov w5, #3
    movz w6, #0xD244
    movk w6, #0xFFA8, lsl #16
    bl .Ldraw_rect
    mov x0, x23
    mov w1, w22
    mov w2, #24
    mov w3, #112
    mov w4, #3
    mov w5, #56
    movz w6, #0xD244
    movk w6, #0xFFA8, lsl #16
    bl .Ldraw_rect
    mov x0, x23
    mov w1, w22
    mov w2, #42
    mov w3, #126
    mov w4, #3
    mov w5, #28
    movz w6, #0xD244
    movk w6, #0xFFA8, lsl #16
    bl .Ldraw_rect
.Laddress_not_selected:

    // Content card and placeholder content bars.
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

    // Bottom navigation strip.
    mov x0, x23
    mov w1, w22
    mov w2, wzr
    sub w3, w21, #84
    mov w4, w20
    mov w5, #84
    movz w6, #0x2118
    movk w6, #0xFF2C, lsl #16
    bl .Ldraw_rect

    // Left control: active on startup and mode 2.
    adrp x9, .Lg_mode
    ldr w9, [x9, :lo12:.Lg_mode]
    cmp w9, #0
    b.eq .Lleft_active
    cmp w9, #2
    b.eq .Lleft_active
    movz w6, #0x5147
    movk w6, #0xFF5B, lsl #16
    b .Lleft_draw
.Lleft_active:
    movz w6, #0xD244
    movk w6, #0xFFA8, lsl #16
.Lleft_draw:
    mov x0, x23
    mov w1, w22
    mov w2, #52
    sub w3, w21, #54
    mov w4, #34
    mov w5, #6
    bl .Ldraw_rect

    // Center control: active on mode 3.
    adrp x9, .Lg_mode
    ldr w9, [x9, :lo12:.Lg_mode]
    cmp w9, #3
    b.eq .Lcenter_active
    movz w6, #0x5147
    movk w6, #0xFF5B, lsl #16
    b .Lcenter_draw
.Lcenter_active:
    movz w6, #0xD244
    movk w6, #0xFFA8, lsl #16
.Lcenter_draw:
    mov x0, x23
    mov w1, w22
    lsr w2, w20, #1
    sub w2, w2, #17
    sub w3, w21, #54
    mov w4, #34
    mov w5, #6
    bl .Ldraw_rect

    // Right control: active on mode 4.
    adrp x9, .Lg_mode
    ldr w9, [x9, :lo12:.Lg_mode]
    cmp w9, #4
    b.eq .Lright_active
    movz w6, #0x5147
    movk w6, #0xFF5B, lsl #16
    b .Lright_draw
.Lright_active:
    movz w6, #0xD244
    movk w6, #0xFFA8, lsl #16
.Lright_draw:
    mov x0, x23
    mov w1, w22
    sub w2, w20, #86
    sub w3, w21, #54
    mov w4, #34
    mov w5, #6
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

.bss
.p2align 3
.Lg_window:
    .xword 0
.Lg_queue:
    .xword 0
.Lg_width:
    .word 0
.Lg_height:
    .word 0
.Lg_mode:
    .word 0

.section .note.GNU-stack,"",%progbits
