/* AsmBrowser 0.3: responsive ARM64 UI, clipping, and scaled touch hitboxes. */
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
    str x10, [x9, #56]
    adrp x10, .Lwindow_resized
    add x10, x10, :lo12:.Lwindow_resized
    str x10, [x9, #64]
    adrp x10, .Lwindow_redraw
    add x10, x10, :lo12:.Lwindow_redraw
    str x10, [x9, #72]
    adrp x10, .Lwindow_destroyed
    add x10, x10, :lo12:.Lwindow_destroyed
    str x10, [x9, #80]
    adrp x10, .Linput_queue_created
    add x10, x10, :lo12:.Linput_queue_created
    str x10, [x9, #88]
    adrp x10, .Linput_queue_destroyed
    add x10, x10, :lo12:.Linput_queue_destroyed
    str x10, [x9, #96]
    // Keep the system WebView in sync with the NativeActivity lifecycle.
    adrp x10, .Lactivity_resume
    add x10, x10, :lo12:.Lactivity_resume
    str x10, [x9, #8]
    adrp x10, .Lactivity_pause
    add x10, x10, :lo12:.Lactivity_pause
    str x10, [x9, #24]
    adrp x10, .Lactivity_destroy
    add x10, x10, :lo12:.Lactivity_destroy
    str x10, [x9, #40]
    // Create the real web view using Android framework classes via JNI.
    bl .Lwebview_init
    ldp x29, x30, [sp], #16
    ret
.size ANativeActivity_onCreate, .-ANativeActivity_onCreate

.p2align 2
.Lwindow_created:
    stp x29, x30, [sp, #-32]!
    stp x19, x20, [sp, #16]
    mov x19, x1
    adrp x9, .Lg_window
    str x19, [x9, :lo12:.Lg_window]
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

/* Attach input events to the Activity's existing UI-thread looper. */
.p2align 2
.Linput_queue_created:
    stp x29, x30, [sp, #-32]!
    stp x19, x20, [sp, #16]
    mov x20, x1
    adrp x9, .Lg_queue
    str x20, [x9, :lo12:.Lg_queue]
    bl ALooper_forThread
    cbz x0, .Linput_attach_failed
    mov x1, x0
    mov x0, x20
    mov w2, #1
    adrp x3, .Linput_callback
    add x3, x3, :lo12:.Linput_callback
    mov x4, xzr
    bl AInputQueue_attachLooper
    b .Linput_attach_done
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

/* ALooper callback: drain the queue, process completed touch gestures. */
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
    cmp w0, #1                         // AINPUT_EVENT_TYPE_KEY
    b.eq .Linput_key_event
    cmp w0, #2                         // AINPUT_EVENT_TYPE_MOTION
    b.ne .Linput_finish_event

    mov x0, x20
    bl AMotionEvent_getAction
    and w0, w0, #0xff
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
    b .Linput_finish_event

.Linput_key_event:
    // Use Android's Back key to navigate the WebView history when available.
    mov x0, x20
    bl AKeyEvent_getAction
    cmp w0, #1                         // AKEY_EVENT_ACTION_UP
    b.ne .Linput_finish_event
    mov x0, x20
    bl AKeyEvent_getKeyCode
    cmp w0, #4                         // AKEYCODE_BACK
    b.ne .Linput_finish_event
    bl .Lwebview_go_back
    b .Linput_finish_event

.Linput_finish_event:
    mov x0, x19
    mov x1, x20
    mov w2, #1
    bl AInputQueue_finishEvent
    b .Linput_event_loop

.Linput_queue_empty:
    add sp, sp, #16
.Linput_callback_done:
    mov w0, #1
    ldp x23, x24, [sp, #48]
    ldp x21, x22, [sp, #32]
    ldp x19, x20, [sp, #16]
    ldp x29, x30, [sp], #64
    ret

/* Convert device-pixel touch positions to a 360-unit logical layout. */
.p2align 2
.Lhandle_touch:
    stp x29, x30, [sp, #-32]!
    stp x19, x20, [sp, #16]
    mov w19, w0
    mov w20, w1

    adrp x9, .Lg_width
    ldr w10, [x9, :lo12:.Lg_width]
    cbz w10, .Ltouch_done
    mov w11, #360
    mul w19, w19, w11
    udiv w19, w19, w10

    mov w11, #360
    mul w20, w20, w11
    udiv w20, w20, w10
    adrp x9, .Lg_vheight
    ldr w10, [x9, :lo12:.Lg_vheight]

    cmp w20, #108
    b.lt .Ltouch_check_bottom
    cmp w20, #166
    b.le .Ltouch_url
.Ltouch_check_bottom:
    sub w11, w10, #84
    cmp w20, w11
    b.ge .Ltouch_bottom
    cmp w20, #190
    b.lt .Ltouch_done
    cmp w20, w10
    b.ge .Ltouch_done
    mov w12, #5
    b .Ltouch_store

.Ltouch_url:
    mov w12, #1
    b .Ltouch_store

.Ltouch_bottom:
    mov w11, #120
    cmp w19, w11
    b.lt .Ltouch_back
    mov w11, #240
    cmp w19, w11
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
    ldr w20, [sp, #0]                  // width, physical pixels
    ldr w21, [sp, #4]                  // height, physical pixels
    ldr w22, [sp, #8]                  // stride, physical pixels
    ldr x23, [sp, #16]                 // pixel pointer

    adrp x9, .Lg_width
    str w20, [x9, :lo12:.Lg_width]
    adrp x9, .Lg_height
    str w21, [x9, :lo12:.Lg_height]
    cbz w20, .Lrender_unlock_only
    mov w10, #360
    mul w10, w21, w10
    udiv w10, w10, w20
    adrp x9, .Lg_vheight
    str w10, [x9, :lo12:.Lg_vheight]

    // Full viewport background.
    mov x0, x23
    mov w1, w22
    mov w2, wzr
    mov w3, wzr
    mov w4, #360
    mov w5, w10
    movz w6, #0x170F
    movk w6, #0xFF20, lsl #16
    bl .Ldraw_rect

    // Header.
    mov x0, x23
    mov w1, w22
    mov w2, wzr
    mov w3, wzr
    mov w4, #360
    mov w5, #88
    movz w6, #0x2118
    movk w6, #0xFF2C, lsl #16
    bl .Ldraw_rect

    // Brand mark.
    mov x0, x23
    mov w1, w22
    mov w2, #20
    mov w3, #20
    mov w4, #44
    mov w5, #44
    movz w6, #0xD244
    movk w6, #0xFFA8, lsl #16
    bl .Ldraw_rect

    // URL field.
    mov x0, x23
    mov w1, w22
    mov w2, #16
    mov w3, #108
    mov w4, #328
    mov w5, #58
    movz w6, #0x3024
    movk w6, #0xFF3B, lsl #16
    bl .Ldraw_rect

    adrp x9, .Lg_mode
    ldr w9, [x9, :lo12:.Lg_mode]
    cmp w9, #1
    b.ne .Laddress_not_selected
    // Accent border around the selected URL field.
    mov x0, x23
    mov w1, w22
    mov w2, #16
    mov w3, #108
    mov w4, #328
    mov w5, #3
    movz w6, #0xD244
    movk w6, #0xFFA8, lsl #16
    bl .Ldraw_rect
    mov x0, x23
    mov w1, w22
    mov w2, #16
    mov w3, #163
    mov w4, #328
    mov w5, #3
    movz w6, #0xD244
    movk w6, #0xFFA8, lsl #16
    bl .Ldraw_rect
    mov x0, x23
    mov w1, w22
    mov w2, #16
    mov w3, #108
    mov w4, #3
    mov w5, #58
    movz w6, #0xD244
    movk w6, #0xFFA8, lsl #16
    bl .Ldraw_rect
    mov x0, x23
    mov w1, w22
    mov w2, #341
    mov w3, #108
    mov w4, #3
    mov w5, #58
    movz w6, #0xD244
    movk w6, #0xFFA8, lsl #16
    bl .Ldraw_rect
.Laddress_not_selected:

    // Content card. Its height follows the available viewport.
    adrp x9, .Lg_vheight
    ldr w10, [x9, :lo12:.Lg_vheight]
    sub w10, w10, #304
    cmp w10, #180
    b.ge .Lcard_height_ready
    mov w10, #180
.Lcard_height_ready:
    mov x0, x23
    mov w1, w22
    mov w2, #16
    mov w3, #190
    mov w4, #328
    mov w5, w10
    movz w6, #0x2B22
    movk w6, #0xFF35, lsl #16
    bl .Ldraw_rect

    // Content placeholder lines stay inside the card.
    mov x0, x23
    mov w1, w22
    mov w2, #34
    mov w3, #222
    mov w4, #240
    mov w5, #10
    movz w6, #0x5147
    movk w6, #0xFF5B, lsl #16
    bl .Ldraw_rect

    mov x0, x23
    mov w1, w22
    mov w2, #34
    mov w3, #254
    mov w4, #192
    mov w5, #7
    movz w6, #0x5147
    movk w6, #0xFF5B, lsl #16
    bl .Ldraw_rect

    mov x0, x23
    mov w1, w22
    mov w2, #34
    mov w3, #278
    mov w4, #152
    mov w5, #7
    movz w6, #0x5147
    movk w6, #0xFF5B, lsl #16
    bl .Ldraw_rect

    // Bottom navigation is anchored to the actual usable window height.
    adrp x9, .Lg_vheight
    ldr w10, [x9, :lo12:.Lg_vheight]
    sub w10, w10, #84
    mov x0, x23
    mov w1, w22
    mov w2, wzr
    mov w3, w10
    mov w4, #360
    mov w5, #84
    movz w6, #0x2118
    movk w6, #0xFF2C, lsl #16
    bl .Ldraw_rect

    // Three responsive control indicators.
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
    mov w2, #42
    adrp x9, .Lg_vheight
    ldr w3, [x9, :lo12:.Lg_vheight]
    sub w3, w3, #54
    mov w4, #40
    mov w5, #8
    bl .Ldraw_rect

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
    mov w2, #160
    adrp x9, .Lg_vheight
    ldr w3, [x9, :lo12:.Lg_vheight]
    sub w3, w3, #54
    mov w4, #40
    mov w5, #8
    bl .Ldraw_rect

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
    mov w2, #278
    adrp x9, .Lg_vheight
    ldr w3, [x9, :lo12:.Lg_vheight]
    sub w3, w3, #54
    mov w4, #40
    mov w5, #8
    bl .Ldraw_rect

    mov x0, x19
    bl ANativeWindow_unlockAndPost
    b .Lrender_cleanup

.Lrender_unlock_only:
    mov x0, x19
    bl ANativeWindow_unlockAndPost
.Lrender_cleanup:
.Lrender_no_unlock:
    add sp, sp, #64
    ldp x23, x24, [sp, #48]
    ldp x21, x22, [sp, #32]
    ldp x19, x20, [sp, #16]
    ldp x29, x30, [sp], #64
.Lrender_return:
    ret

/*
 * draw_rect(bits, stride, x, y, width, height, rgba)
 * All geometry is in 360-unit logical coordinates. A uniform scale is
 * derived from the actual window width; every rectangle is clipped.
 */
.p2align 2
.Ldraw_rect:
    cbz w4, .Ldraw_rect_done
    cbz w5, .Ldraw_rect_done
    stp x19, x20, [sp, #-32]!
    stp x21, x22, [sp, #16]
    mov x19, x0
    mov w20, w1
    mov w21, w6

    adrp x9, .Lg_width
    ldr w12, [x9, :lo12:.Lg_width]
    cbz w12, .Ldraw_rect_restore
    mov w14, #360

    mul w2, w2, w12
    udiv w2, w2, w14
    mul w3, w3, w12
    udiv w3, w3, w14
    mul w4, w4, w12
    udiv w4, w4, w14
    mul w5, w5, w12
    udiv w5, w5, w14

    // Clip right/bottom edges to the real ANativeWindow buffer.
    cmp w2, w12
    b.hs .Ldraw_rect_restore
    adrp x9, .Lg_height
    ldr w13, [x9, :lo12:.Lg_height]
    cmp w3, w13
    b.hs .Ldraw_rect_restore

    sub w14, w12, w2
    cmp w4, w14
    csel w4, w4, w14, ls
    sub w14, w13, w3
    cmp w5, w14
    csel w5, w5, w14, ls
    cbz w4, .Ldraw_rect_restore
    cbz w5, .Ldraw_rect_restore

    uxtw x9, w20
    uxtw x10, w2
    uxtw x11, w3
    mul x8, x11, x9
    add x8, x8, x10
    lsl x8, x8, #2
    add x8, x19, x8
    mov w15, w5
.Lrect_row:
    mov x16, x8
    mov w17, w4
.Lrect_col:
    str w21, [x16], #4
    subs w17, w17, #1
    b.ne .Lrect_col
    add x8, x8, x9, lsl #2
    subs w15, w15, #1
    b.ne .Lrect_row

.Ldraw_rect_restore:
    ldp x21, x22, [sp, #16]
    ldp x19, x20, [sp], #32
.Ldraw_rect_done:
    ret


/* -------------------------------------------------------------------------
 * Android System WebView bridge.
 *
 * The application logic remains AArch64 Assembly. JNI calls instantiate the
 * platform-provided android.webkit.WebView and its WebViewClient; no Java,
 * Kotlin, C, or C++ application source is added to the APK.
 * ------------------------------------------------------------------------- */

.p2align 2
.Lwebview_init:
    stp x29, x30, [sp, #-96]!
    mov x29, sp
    stp x19, x20, [sp, #16]
    stp x21, x22, [sp, #32]
    stp x23, x24, [sp, #48]
    stp x25, x26, [sp, #64]
    stp x27, x28, [sp, #80]
    sub sp, sp, #64

    // ANativeActivity: env at +16, Activity jobject at +24.
    mov x27, x0
    ldr x19, [x27, #16]
    ldr x20, [x27, #24]
    cbz x19, .Lwebview_init_done
    adrp x9, .Lg_env
    str x19, [x9, :lo12:.Lg_env]

    // new WebView(activity)
    mov x0, x19
    adrp x1, .Lstr_webview_class
    add x1, x1, :lo12:.Lstr_webview_class
    bl .Ljni_find_class
    cbz x0, .Lwebview_init_done
    mov x22, x0

    mov x0, x19
    mov x1, x22
    adrp x2, .Lstr_init
    add x2, x2, :lo12:.Lstr_init
    adrp x3, .Lstr_webview_ctor_sig
    add x3, x3, :lo12:.Lstr_webview_ctor_sig
    bl .Ljni_get_method
    cbz x0, .Lwebview_init_done
    mov x23, x0
    str x20, [sp]
    mov x0, x19
    mov x1, x22
    mov x2, x23
    mov x3, sp
    bl .Ljni_new_object
    cbz x0, .Lwebview_init_done
    mov x21, x0

    // Keep the WebView in a global reference for lifecycle/back callbacks.
    mov x0, x19
    mov x1, x21
    bl .Ljni_new_global
    cbz x0, .Lwebview_init_done
    mov x21, x0
    adrp x9, .Lg_webview
    str x21, [x9, :lo12:.Lg_webview]

    // Replace NativeActivity's native surface content with the WebView.
    mov x0, x19
    adrp x1, .Lstr_activity_class
    add x1, x1, :lo12:.Lstr_activity_class
    bl .Ljni_find_class
    cbz x0, .Lwebview_init_done
    mov x25, x0

    // NativeActivity normally takes over the Window's surface and input
    // queue. Release both so Android's normal View system can draw the
    // WebView, deliver touch/key events, and show the soft keyboard.
    mov x0, x19
    mov x1, x25
    adrp x2, .Lstr_get_window
    add x2, x2, :lo12:.Lstr_get_window
    adrp x3, .Lstr_get_window_sig
    add x3, x3, :lo12:.Lstr_get_window_sig
    bl .Ljni_get_method
    cbz x0, .Lwebview_init_done
    mov x23, x0
    mov x0, x19
    mov x1, x20
    mov x2, x23
    mov x3, xzr
    bl .Ljni_call_object
    cbz x0, .Lwebview_init_done
    mov x24, x0

    mov x0, x19
    adrp x1, .Lstr_window_class
    add x1, x1, :lo12:.Lstr_window_class
    bl .Ljni_find_class
    cbz x0, .Lwebview_init_done
    mov x22, x0

    mov x0, x19
    mov x1, x22
    adrp x2, .Lstr_take_surface
    add x2, x2, :lo12:.Lstr_take_surface
    adrp x3, .Lstr_take_surface_sig
    add x3, x3, :lo12:.Lstr_take_surface_sig
    bl .Ljni_get_method
    cbz x0, .Lwebview_init_done
    mov x23, x0
    mov x0, x19
    mov x1, x24
    mov x2, x23
    mov x3, xzr
    bl .Ljni_call_void

    mov x0, x19
    mov x1, x22
    adrp x2, .Lstr_take_input_queue
    add x2, x2, :lo12:.Lstr_take_input_queue
    adrp x3, .Lstr_take_input_queue_sig
    add x3, x3, :lo12:.Lstr_take_input_queue_sig
    bl .Ljni_get_method
    cbz x0, .Lwebview_init_done
    mov x23, x0
    mov x0, x19
    mov x1, x24
    mov x2, x23
    mov x3, xzr
    bl .Ljni_call_void

    // Now install the WebView as the normal content view.
    mov x0, x19
    mov x1, x25
    adrp x2, .Lstr_set_content_view
    add x2, x2, :lo12:.Lstr_set_content_view
    adrp x3, .Lstr_set_content_view_sig
    add x3, x3, :lo12:.Lstr_set_content_view_sig
    bl .Ljni_get_method
    cbz x0, .Lwebview_init_done
    mov x23, x0
    str x21, [sp]
    mov x0, x19
    mov x1, x20
    mov x2, x23
    mov x3, sp
    bl .Ljni_call_void

    // A WebViewClient keeps ordinary links and redirects inside this app.
    mov x0, x19
    adrp x1, .Lstr_webview_class
    add x1, x1, :lo12:.Lstr_webview_class
    bl .Ljni_find_class
    cbz x0, .Lwebview_init_done
    mov x22, x0
    mov x0, x19
    adrp x1, .Lstr_webview_client_class
    add x1, x1, :lo12:.Lstr_webview_client_class
    bl .Ljni_find_class
    cbz x0, .Lwebview_init_done
    mov x24, x0
    mov x0, x19
    mov x1, x24
    adrp x2, .Lstr_init
    add x2, x2, :lo12:.Lstr_init
    adrp x3, .Lstr_void_ctor_sig
    add x3, x3, :lo12:.Lstr_void_ctor_sig
    bl .Ljni_get_method
    cbz x0, .Lwebview_init_done
    mov x23, x0
    mov x0, x19
    mov x1, x24
    mov x2, x23
    mov x3, xzr
    bl .Ljni_new_object
    cbz x0, .Lwebview_init_done
    mov x25, x0

    mov x0, x19
    mov x1, x22
    adrp x2, .Lstr_set_webview_client
    add x2, x2, :lo12:.Lstr_set_webview_client
    adrp x3, .Lstr_set_webview_client_sig
    add x3, x3, :lo12:.Lstr_set_webview_client_sig
    bl .Ljni_get_method
    cbz x0, .Lwebview_init_done
    mov x23, x0
    str x25, [sp]
    mov x0, x19
    mov x1, x21
    mov x2, x23
    mov x3, sp
    bl .Ljni_call_void

    // Configure the engine for normal, secure web browsing and mobile pages.
    mov x0, x19
    mov x1, x22
    adrp x2, .Lstr_get_settings
    add x2, x2, :lo12:.Lstr_get_settings
    adrp x3, .Lstr_get_settings_sig
    add x3, x3, :lo12:.Lstr_get_settings_sig
    bl .Ljni_get_method
    cbz x0, .Lwebview_init_done
    mov x23, x0
    mov x0, x19
    mov x1, x21
    mov x2, x23
    mov x3, xzr
    bl .Ljni_call_object
    cbz x0, .Lwebview_init_done
    mov x24, x0

    mov x0, x19
    adrp x1, .Lstr_websettings_class
    add x1, x1, :lo12:.Lstr_websettings_class
    bl .Ljni_find_class
    cbz x0, .Lwebview_init_done
    mov x22, x0

    // JavaScript enabled: required by many modern sites.
    mov x0, x19
    mov x1, x22
    adrp x2, .Lstr_set_js
    add x2, x2, :lo12:.Lstr_set_js
    adrp x3, .Lstr_bool_sig
    add x3, x3, :lo12:.Lstr_bool_sig
    bl .Ljni_get_method
    mov x23, x0
    mov x0, x19
    mov x1, x24
    mov x2, x23
    mov w3, #1
    bl .Ljni_call_boolean_void

    // DOM storage.
    mov x0, x19
    mov x1, x22
    adrp x2, .Lstr_set_dom
    add x2, x2, :lo12:.Lstr_set_dom
    adrp x3, .Lstr_bool_sig
    add x3, x3, :lo12:.Lstr_bool_sig
    bl .Ljni_get_method
    mov x23, x0
    mov x0, x19
    mov x1, x24
    mov x2, x23
    mov w3, #1
    bl .Ljni_call_boolean_void

    // Responsive page scaling on mobile sites.
    mov x0, x19
    mov x1, x22
    adrp x2, .Lstr_set_overview
    add x2, x2, :lo12:.Lstr_set_overview
    adrp x3, .Lstr_bool_sig
    add x3, x3, :lo12:.Lstr_bool_sig
    bl .Ljni_get_method
    mov x23, x0
    mov x0, x19
    mov x1, x24
    mov x2, x23
    mov w3, #1
    bl .Ljni_call_boolean_void

    mov x0, x19
    mov x1, x22
    adrp x2, .Lstr_set_wide_view
    add x2, x2, :lo12:.Lstr_set_wide_view
    adrp x3, .Lstr_bool_sig
    add x3, x3, :lo12:.Lstr_bool_sig
    bl .Ljni_get_method
    mov x23, x0
    mov x0, x19
    mov x1, x24
    mov x2, x23
    mov w3, #1
    bl .Ljni_call_boolean_void

    // Pinch zoom, without the old on-screen zoom buttons.
    mov x0, x19
    mov x1, x22
    adrp x2, .Lstr_set_support_zoom
    add x2, x2, :lo12:.Lstr_set_support_zoom
    adrp x3, .Lstr_bool_sig
    add x3, x3, :lo12:.Lstr_bool_sig
    bl .Ljni_get_method
    mov x23, x0
    mov x0, x19
    mov x1, x24
    mov x2, x23
    mov w3, #1
    bl .Ljni_call_boolean_void

    mov x0, x19
    mov x1, x22
    adrp x2, .Lstr_set_builtin_zoom
    add x2, x2, :lo12:.Lstr_set_builtin_zoom
    adrp x3, .Lstr_bool_sig
    add x3, x3, :lo12:.Lstr_bool_sig
    bl .Ljni_get_method
    mov x23, x0
    mov x0, x19
    mov x1, x24
    mov x2, x23
    mov w3, #1
    bl .Ljni_call_boolean_void

    mov x0, x19
    mov x1, x22
    adrp x2, .Lstr_set_display_zoom
    add x2, x2, :lo12:.Lstr_set_display_zoom
    adrp x3, .Lstr_bool_sig
    add x3, x3, :lo12:.Lstr_bool_sig
    bl .Ljni_get_method
    mov x23, x0
    mov x0, x19
    mov x1, x24
    mov x2, x23
    mov w3, #0
    bl .Ljni_call_boolean_void

    // Do not allow arbitrary JavaScript-created windows/popups.
    mov x0, x19
    mov x1, x22
    adrp x2, .Lstr_set_js_popups
    add x2, x2, :lo12:.Lstr_set_js_popups
    adrp x3, .Lstr_bool_sig
    add x3, x3, :lo12:.Lstr_bool_sig
    bl .Ljni_get_method
    mov x23, x0
    mov x0, x19
    mov x1, x24
    mov x2, x23
    mov w3, #0
    bl .Ljni_call_boolean_void

    // Disable local file/content access for pages loaded from the network.
    mov x0, x19
    mov x1, x22
    adrp x2, .Lstr_set_file_access
    add x2, x2, :lo12:.Lstr_set_file_access
    adrp x3, .Lstr_bool_sig
    add x3, x3, :lo12:.Lstr_bool_sig
    bl .Ljni_get_method
    mov x23, x0
    mov x0, x19
    mov x1, x24
    mov x2, x23
    mov w3, #0
    bl .Ljni_call_boolean_void

    mov x0, x19
    mov x1, x22
    adrp x2, .Lstr_set_content_access
    add x2, x2, :lo12:.Lstr_set_content_access
    adrp x3, .Lstr_bool_sig
    add x3, x3, :lo12:.Lstr_bool_sig
    bl .Ljni_get_method
    mov x23, x0
    mov x0, x19
    mov x1, x24
    mov x2, x23
    mov w3, #0
    bl .Ljni_call_boolean_void

    // Build the start/search page as UTF-8 and load it with a stable HTTPS
    // origin so the page can use normal Web APIs and local storage.
    mov x0, x19
    adrp x1, .Lstr_webview_class
    add x1, x1, :lo12:.Lstr_webview_class
    bl .Ljni_find_class
    cbz x0, .Lwebview_init_done
    mov x22, x0

    mov x0, x19
    adrp x1, .Lstr_home_base
    add x1, x1, :lo12:.Lstr_home_base
    bl .Ljni_new_string_utf
    str x0, [sp, #0]

    mov x0, x19
    adrp x1, .Lstr_home_html
    add x1, x1, :lo12:.Lstr_home_html
    bl .Ljni_new_string_utf
    str x0, [sp, #8]

    mov x0, x19
    adrp x1, .Lstr_html_mime
    add x1, x1, :lo12:.Lstr_html_mime
    bl .Ljni_new_string_utf
    str x0, [sp, #16]

    mov x0, x19
    adrp x1, .Lstr_utf8
    add x1, x1, :lo12:.Lstr_utf8
    bl .Ljni_new_string_utf
    str x0, [sp, #24]
    str xzr, [sp, #32]

    mov x0, x19
    mov x1, x22
    adrp x2, .Lstr_load_data_base
    add x2, x2, :lo12:.Lstr_load_data_base
    adrp x3, .Lstr_load_data_base_sig
    add x3, x3, :lo12:.Lstr_load_data_base_sig
    bl .Ljni_get_method
    cbz x0, .Lwebview_init_done
    mov x23, x0
    mov x0, x19
    mov x1, x21
    mov x2, x23
    mov x3, sp
    bl .Ljni_call_void

.Lwebview_init_done:
    add sp, sp, #64
    ldp x27, x28, [sp, #80]
    ldp x25, x26, [sp, #64]
    ldp x23, x24, [sp, #48]
    ldp x21, x22, [sp, #32]
    ldp x19, x20, [sp, #16]
    ldp x29, x30, [sp], #96
    ret

/* JNI table-call helpers. Every operation is followed by an exception check.
 * A Java exception is cleared and reported as a null/zero result, preventing
 * a pending exception or null method ID from aborting the native process.
 */
.p2align 2
.Ljni_check_exception:
    stp x29, x30, [sp, #-32]!
    stp x19, x20, [sp, #16]
    mov x19, x0
    mov x20, x1
    ldr x9, [x19]
    ldr x16, [x9, #120]               // ExceptionOccurred (15)
    mov x0, x19
    blr x16
    cbz x0, .Ljni_check_ok
    mov x0, x19
    ldr x9, [x0]
    ldr x16, [x9, #136]               // ExceptionClear (17)
    blr x16
    mov x20, xzr
.Ljni_check_ok:
    mov x0, x20
    ldp x19, x20, [sp, #16]
    ldp x29, x30, [sp], #32
    ret

.p2align 2
.Ljni_find_class:
    stp x29, x30, [sp, #-16]!
    str x0, [sp]
    ldr x9, [x0]
    ldr x16, [x9, #48]                // FindClass (6)
    blr x16
    mov x1, x0
    ldr x0, [sp]
    bl .Ljni_check_exception
    ldp x29, x30, [sp], #16
    ret

.p2align 2
.Ljni_get_method:
    stp x29, x30, [sp, #-16]!
    str x0, [sp]
    ldr x9, [x0]
    ldr x16, [x9, #264]               // GetMethodID (33)
    blr x16
    mov x1, x0
    ldr x0, [sp]
    bl .Ljni_check_exception
    ldp x29, x30, [sp], #16
    ret

.p2align 2
.Ljni_new_object:
    cbz x2, .Ljni_new_object_null
    stp x29, x30, [sp, #-16]!
    str x0, [sp]
    ldr x9, [x0]
    ldr x16, [x9, #240]               // NewObjectA (30)
    blr x16
    mov x1, x0
    ldr x0, [sp]
    bl .Ljni_check_exception
    ldp x29, x30, [sp], #16
    ret
.Ljni_new_object_null:
    mov x0, xzr
    ret

.p2align 2
.Ljni_new_global:
    stp x29, x30, [sp, #-16]!
    str x0, [sp]
    ldr x9, [x0]
    ldr x16, [x9, #168]               // NewGlobalRef (21)
    blr x16
    mov x1, x0
    ldr x0, [sp]
    bl .Ljni_check_exception
    ldp x29, x30, [sp], #16
    ret

.p2align 2
.Ljni_call_object:
    cbz x2, .Ljni_call_object_null
    stp x29, x30, [sp, #-16]!
    str x0, [sp]
    ldr x9, [x0]
    ldr x16, [x9, #288]               // CallObjectMethodA (36)
    blr x16
    mov x1, x0
    ldr x0, [sp]
    bl .Ljni_check_exception
    ldp x29, x30, [sp], #16
    ret
.Ljni_call_object_null:
    mov x0, xzr
    ret

.p2align 2
.Ljni_call_void:
    cbz x2, .Ljni_call_void_null
    stp x29, x30, [sp, #-16]!
    str x0, [sp]
    ldr x9, [x0]
    ldr x16, [x9, #504]               // CallVoidMethodA (63)
    blr x16
    mov x1, xzr
    ldr x0, [sp]
    bl .Ljni_check_exception
    ldp x29, x30, [sp], #16
    ret
.Ljni_call_void_null:
    mov x0, xzr
    ret

.p2align 2
.Ljni_new_string_utf:
    stp x29, x30, [sp, #-16]!
    str x0, [sp]
    ldr x9, [x0]
    ldr x16, [x9, #1336]              // NewStringUTF (167)
    blr x16
    mov x1, x0
    ldr x0, [sp]
    bl .Ljni_check_exception
    ldp x29, x30, [sp], #16
    ret

.p2align 2
.Ljni_call_boolean_void:
    cbz x2, .Ljni_call_boolean_void_null
    stp x29, x30, [sp, #-32]!
    str x0, [sp, #0]
    str w3, [sp, #16]
    str xzr, [sp, #24]
    add x3, sp, #16
    ldr x9, [x0]
    ldr x16, [x9, #504]               // CallVoidMethodA (63)
    blr x16
    mov x1, xzr
    ldr x0, [sp, #0]
    bl .Ljni_check_exception
    ldp x29, x30, [sp], #32
    ret
.Ljni_call_boolean_void_null:
    mov x0, xzr
    ret

.p2align 2
.Ljni_call_boolean:
    cbz x2, .Ljni_call_boolean_null
    stp x29, x30, [sp, #-16]!
    str x0, [sp]
    ldr x9, [x0]
    ldr x16, [x9, #312]               // CallBooleanMethodA (39)
    blr x16
    mov x1, x0
    ldr x0, [sp]
    bl .Ljni_check_exception
    ldp x29, x30, [sp], #16
    ret
.Ljni_call_boolean_null:
    mov x0, xzr
    ret

/* Try WebView.goBack() when the Android Back key is received. */
.p2align 2
.Lwebview_go_back:
    stp x29, x30, [sp, #-48]!
    stp x19, x20, [sp, #16]
    stp x21, x22, [sp, #32]
    adrp x9, .Lg_env
    ldr x19, [x9, :lo12:.Lg_env]
    adrp x9, .Lg_webview
    ldr x20, [x9, :lo12:.Lg_webview]
    cbz x19, .Lwebview_back_done
    cbz x20, .Lwebview_back_done

    mov x0, x19
    adrp x1, .Lstr_webview_class
    add x1, x1, :lo12:.Lstr_webview_class
    bl .Ljni_find_class
    cbz x0, .Lwebview_back_done
    mov x21, x0
    mov x0, x19
    mov x1, x21
    adrp x2, .Lstr_can_go_back
    add x2, x2, :lo12:.Lstr_can_go_back
    adrp x3, .Lstr_bool_return_sig
    add x3, x3, :lo12:.Lstr_bool_return_sig
    bl .Ljni_get_method
    cbz x0, .Lwebview_back_done
    mov x22, x0
    mov x0, x19
    mov x1, x20
    mov x2, x22
    mov x3, xzr
    bl .Ljni_call_boolean
    cbz w0, .Lwebview_back_done

    mov x0, x19
    mov x1, x21
    adrp x2, .Lstr_go_back
    add x2, x2, :lo12:.Lstr_go_back
    adrp x3, .Lstr_void_ctor_sig
    add x3, x3, :lo12:.Lstr_void_ctor_sig
    bl .Ljni_get_method
    cbz x0, .Lwebview_back_done
    mov x22, x0
    mov x0, x19
    mov x1, x20
    mov x2, x22
    mov x3, xzr
    bl .Ljni_call_void

.Lwebview_back_done:
    ldp x21, x22, [sp, #32]
    ldp x19, x20, [sp, #16]
    ldp x29, x30, [sp], #48
    ret

/* Pause/resume/destroy callbacks keep WebView timers and native resources tidy. */
.p2align 2
.Lactivity_resume:
    b .Lwebview_resume

.p2align 2
.Lactivity_pause:
    b .Lwebview_pause

.p2align 2
.Lactivity_destroy:
    b .Lwebview_destroy

.Lwebview_resume:
    b .Lwebview_lifecycle_resume
.Lwebview_pause:
    b .Lwebview_lifecycle_pause
.Lwebview_destroy:
    b .Lwebview_lifecycle_destroy

.Lwebview_lifecycle_resume:
    mov x2, #1
    b .Lwebview_lifecycle
.Lwebview_lifecycle_pause:
    mov x2, #2
    b .Lwebview_lifecycle
.Lwebview_lifecycle_destroy:
    mov x2, #3
.Lwebview_lifecycle:
    stp x29, x30, [sp, #-48]!
    stp x19, x20, [sp, #16]
    stp x21, x22, [sp, #32]
    mov w22, w2
    adrp x9, .Lg_env
    ldr x19, [x9, :lo12:.Lg_env]
    adrp x9, .Lg_webview
    ldr x20, [x9, :lo12:.Lg_webview]
    cbz x19, .Lwebview_lifecycle_done
    cbz x20, .Lwebview_lifecycle_done
    mov x0, x19
    adrp x1, .Lstr_webview_class
    add x1, x1, :lo12:.Lstr_webview_class
    bl .Ljni_find_class
    cbz x0, .Lwebview_lifecycle_done
    mov x21, x0
    mov x0, x19
    mov x1, x21
    cmp w22, #1
    b.eq .Lwebview_method_resume
    cmp w22, #2
    b.eq .Lwebview_method_pause
    adrp x2, .Lstr_destroy
    add x2, x2, :lo12:.Lstr_destroy
    b .Lwebview_method_lookup
.Lwebview_method_resume:
    adrp x2, .Lstr_on_resume
    add x2, x2, :lo12:.Lstr_on_resume
    b .Lwebview_method_lookup
.Lwebview_method_pause:
    adrp x2, .Lstr_on_pause
    add x2, x2, :lo12:.Lstr_on_pause
.Lwebview_method_lookup:
    adrp x3, .Lstr_void_ctor_sig
    add x3, x3, :lo12:.Lstr_void_ctor_sig
    bl .Ljni_get_method
    cbz x0, .Lwebview_lifecycle_done
    mov x21, x0
    mov x0, x19
    mov x1, x20
    mov x2, x21
    mov x3, xzr
    bl .Ljni_call_void

    cmp w22, #3
    b.ne .Lwebview_lifecycle_done
    // Delete the global reference after WebView.destroy().
    mov x0, x19
    mov x1, x20
    ldr x9, [x0]
    ldr x16, [x9, #176]                // DeleteGlobalRef (22)
    blr x16
    adrp x9, .Lg_webview
    str xzr, [x9, :lo12:.Lg_webview]

.Lwebview_lifecycle_done:
    ldp x21, x22, [sp, #32]
    ldp x19, x20, [sp, #16]
    ldp x29, x30, [sp], #48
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
.Lg_vheight:
    .word 0
.Lg_mode:
    .word 0
.Lg_env:
    .xword 0
.Lg_webview:
    .xword 0

.section .rodata
.p2align 3
.Lstr_webview_class:       .asciz "android/webkit/WebView"
.Lstr_webview_client_class:.asciz "android/webkit/WebViewClient"
.Lstr_websettings_class:   .asciz "android/webkit/WebSettings"
.Lstr_activity_class:     .asciz "android/app/Activity"
.Lstr_window_class:        .asciz "android/view/Window"
.Lstr_get_window:          .asciz "getWindow"
.Lstr_get_window_sig:      .asciz "()Landroid/view/Window;"
.Lstr_take_surface:        .asciz "takeSurface"
.Lstr_take_surface_sig:    .asciz "(Landroid/view/SurfaceHolder$Callback2;)V"
.Lstr_take_input_queue:    .asciz "takeInputQueue"
.Lstr_take_input_queue_sig:.asciz "(Landroid/view/InputQueue$Callback;)V"
.Lstr_init:                .asciz "<init>"
.Lstr_webview_ctor_sig:    .asciz "(Landroid/content/Context;)V"
.Lstr_void_ctor_sig:       .asciz "()V"
.Lstr_set_content_view:    .asciz "setContentView"
.Lstr_set_content_view_sig:.asciz "(Landroid/view/View;)V"
.Lstr_set_webview_client:  .asciz "setWebViewClient"
.Lstr_set_webview_client_sig:.asciz "(Landroid/webkit/WebViewClient;)V"
.Lstr_get_settings:        .asciz "getSettings"
.Lstr_get_settings_sig:    .asciz "()Landroid/webkit/WebSettings;"
.Lstr_bool_sig:            .asciz "(Z)V"
.Lstr_bool_return_sig:     .asciz "()Z"
.Lstr_set_js:              .asciz "setJavaScriptEnabled"
.Lstr_set_dom:             .asciz "setDomStorageEnabled"
.Lstr_set_overview:        .asciz "setLoadWithOverviewMode"
.Lstr_set_wide_view:       .asciz "setUseWideViewPort"
.Lstr_set_support_zoom:    .asciz "setSupportZoom"
.Lstr_set_builtin_zoom:    .asciz "setBuiltInZoomControls"
.Lstr_set_display_zoom:    .asciz "setDisplayZoomControls"
.Lstr_set_js_popups:       .asciz "setJavaScriptCanOpenWindowsAutomatically"
.Lstr_set_file_access:     .asciz "setAllowFileAccess"
.Lstr_set_content_access:  .asciz "setAllowContentAccess"
.Lstr_load_data_base:      .asciz "loadDataWithBaseURL"
.Lstr_load_data_base_sig:  .asciz "(Ljava/lang/String;Ljava/lang/String;Ljava/lang/String;Ljava/lang/String;Ljava/lang/String;)V"
.Lstr_home_base:           .asciz "https://asmbrowser.local/"
.Lstr_html_mime:           .asciz "text/html"
.Lstr_utf8:                .asciz "UTF-8"
.Lstr_can_go_back:         .asciz "canGoBack"
.Lstr_go_back:             .asciz "goBack"
.Lstr_on_resume:           .asciz "onResume"
.Lstr_on_pause:            .asciz "onPause"
.Lstr_destroy:             .asciz "destroy"
.Lstr_home_html:
    .asciz "<!doctype html><html lang='en'><head><meta charset='utf-8'><meta name='viewport' content='width=device-width,initial-scale=1,viewport-fit=cover'><meta name='color-scheme' content='dark'><title>AsmBrowser</title><style>*{box-sizing:border-box}body{margin:0;min-height:100vh;background:#0b1020;color:#edf2ff;font-family:system-ui,-apple-system,Roboto,Arial,sans-serif;display:flex;justify-content:center;align-items:flex-start;padding:12vh 18px 40px}.wrap{width:min(100%,560px)}.brand{font-size:14px;letter-spacing:.18em;text-transform:uppercase;color:#9aa8c7;font-weight:700}.logo{font-size:40px;font-weight:800;letter-spacing:-.05em;margin:12px 0 8px}.logo span{color:#70a5ff}.sub{color:#9aa8c7;margin:0 0 30px}.search{display:flex;gap:8px;background:#171f33;border:1px solid #34415d;border-radius:17px;padding:7px;box-shadow:0 14px 40px #0005}.search input{min-width:0;flex:1;background:transparent;border:0;outline:0;color:white;font-size:16px;padding:12px}.search button{border:0;border-radius:12px;padding:0 20px;background:#77a8ff;color:#081327;font-weight:800;font-size:15px}.hint{font-size:12px;color:#8090b3;margin:10px 4px 26px}.grid{display:grid;grid-template-columns:repeat(2,minmax(0,1fr));gap:10px}.tile{display:block;text-decoration:none;color:#edf2ff;background:#151e30;border:1px solid #293650;border-radius:14px;padding:17px}.tile b{display:block;margin-bottom:5px}.tile small{color:#91a0bf}.foot{margin-top:30px;text-align:center;color:#7181a3;font-size:11px}</style></head><body><main class='wrap'><div class='brand'>AARCH64 / ANDROID</div><div class='logo'>Asm<span>Browser</span></div><p class='sub'>A small browser, built in Assembly.</p><form class='search' onsubmit='return go()'><input id='q' type='text' placeholder='Search or enter a website address' autocomplete='off' autocapitalize='none' spellcheck='false'><button type='submit'>Go</button></form><div class='hint'>Try a website like example.com, or type something to search.</div><section class='grid'><a class='tile' href='https://www.google.com/'><b>Google</b><small>Search the web</small></a><a class='tile' href='https://www.wikipedia.org/'><b>Wikipedia</b><small>Explore knowledge</small></a><a class='tile' href='https://github.com/'><b>GitHub</b><small>Projects and code</small></a><a class='tile' href='https://example.com/'><b>Example</b><small>Test a simple page</small></a></section><div class='foot'>Web rendering powered by Android System WebView</div></main><script>function go(){let s=document.getElementById('q').value.trim();if(!s)return false;if(!s.startsWith('http://')&&!s.startsWith('https://')){if(s.includes(' ')||!s.includes('.'))s='https://www.google.com/search?q='+encodeURIComponent(s);else s='https://'+s;}location.href=s;return false;}</script></body></html>"

.section .note.GNU-stack,"",%progbits
