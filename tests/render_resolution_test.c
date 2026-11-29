/* Render resolution (supersampling and upscaling): sizes, scaler choice and
   the game-coordinate wrappers, against fake GL entry points; no game or GL is run. */
#define T2_HOOK_TEST
#include "../t2_hook.c"
#include <assert.h>

static int fake_viewport[4], fake_scissor[4];
static float fake_line_width;

static void fake_gl_viewport(int x, int y, int w, int h) {
    fake_viewport[0] = x; fake_viewport[1] = y; fake_viewport[2] = w; fake_viewport[3] = h;
}
static void fake_gl_scissor(int x, int y, int w, int h) {
    fake_scissor[0] = x; fake_scissor[1] = y; fake_scissor[2] = w; fake_scissor[3] = h;
}
static void fake_gl_get_integerv(unsigned pname, int *params) {
    if (pname == GL_VIEWPORT_) memcpy(params, fake_viewport, sizeof fake_viewport);
    else if (pname == GL_SCISSOR_BOX_) memcpy(params, fake_scissor, sizeof fake_scissor);
    else params[0] = 1234;
}
static void fake_gl_line_width(float width) { fake_line_width = width; }

static void set_scale(int game_w, int game_h, int int_w, int int_h) {
    memset(&rt, 0, sizeof rt);
    rt.active = rt.resized = 1;
    rt.game_w = game_w; rt.game_h = game_h; rt.int_w = int_w; rt.int_h = int_h;
    rt.sx = (float)int_w / game_w; rt.sy = (float)int_h / game_h;
    rt.line_scale = (rt.sx + rt.sy) * 0.5f;
    rt.game_viewport[2] = rt.game_scissor[2] = game_w;
    rt.game_viewport[3] = rt.game_scissor[3] = game_h;
}

int main(void) {
    int w, h;
    render_internal_size(1920, 1080, 200, 16384, &w, &h);
    assert(w == 3840 && h == 2160);
    render_internal_size(1366, 768, 150, 16384, &w, &h);
    assert(w == 2049 && h == 1152);
    render_internal_size(1280, 720, 50, 16384, &w, &h);
    assert(w == 640 && h == 360);
    render_internal_size(5120, 2880, 200, 8192, &w, &h);   /* capped, aspect kept */
    assert(w == 8192 && h == 4608);

    assert(render_filter(3840, 2160, 1920, 1080, 0) == RT_FILTER_DOWNSAMPLE);
    assert(render_filter(3840, 2160, 1920, 1080, 1) == RT_FILTER_DOWNSAMPLE);
    assert(render_filter(1280, 720, 1920, 1080, 0) == RT_FILTER_BILINEAR);
    assert(render_filter(1280, 720, 1920, 1080, 1) == RT_FILTER_FSR);
    assert(render_filter(1920, 1080, 1920, 1080, 1) == RT_FILTER_BILINEAR);

    /* Boxes that tile in game pixels still tile after scaling, at any scale. */
    const float scales[] = {0.5f, 0.67f, 0.75f, 1.25f, 1.5f, 2.0f};
    for (size_t s = 0; s < sizeof scales / sizeof scales[0]; s++) {
        int left[4] = {0, 0, 333, 100}, right[4] = {333, 0, 667, 100}, a[4], b[4], back[4];
        rt_scale_box(left, scales[s], scales[s], a);
        rt_scale_box(right, scales[s], scales[s], b);
        assert(a[0] + a[2] == b[0]);
        rt_unscale_box(b, right, scales[s], scales[s], back);   /* the shadow answers exactly */
        assert(memcmp(back, right, sizeof back) == 0);
        if (scales[s] >= 1.0f) {   /* without a shadow, scaling up still inverts exactly */
            int stale[4] = {1, 2, 3, 4};
            rt_unscale_box(b, stale, scales[s], scales[s], back);
            assert(memcmp(back, right, sizeof back) == 0);
        }
    }

    /* The wrappers: the game sets and reads back its own pixels while GL holds scaled ones. */
    real_gl_viewport = fake_gl_viewport;
    real_gl_scissor = fake_gl_scissor;
    real_gl_get_integerv = fake_gl_get_integerv;
    real_gl_line_width = fake_gl_line_width;
    gl_gamma.GetIntegerv = fake_gl_get_integerv;
    set_scale(1280, 720, 2560, 1440);
    gl_viewport_rt(10, 20, 640, 360);
    assert(fake_viewport[0] == 20 && fake_viewport[1] == 40 && fake_viewport[2] == 1280 && fake_viewport[3] == 720);
    int box[4];
    gl_get_integerv_rt(GL_VIEWPORT_, box);
    assert(box[0] == 10 && box[1] == 20 && box[2] == 640 && box[3] == 360);
    gl_scissor_rt(0, 0, 1280, 720);
    assert(fake_scissor[2] == 2560 && fake_scissor[3] == 1440);
    float fbox[4];
    gl_get_floatv_rt(GL_SCISSOR_BOX_, fbox);
    assert(fbox[2] == 1280.0f && fbox[3] == 720.0f);
    int other = 0;
    gl_get_integerv_rt(0x0D33, &other);   /* other queries pass through */
    assert(other == 1234);
    gl_line_width_rt(1.0f);
    assert(fake_line_width == 2.0f);

    /* Scaling down: two game boxes can land on the same pixels; the shadow keeps the answer exact. */
    set_scale(1280, 720, 640, 360);
    gl_viewport_rt(1, 1, 101, 51);
    gl_get_integerv_rt(GL_VIEWPORT_, box);
    assert(box[0] == 1 && box[1] == 1 && box[2] == 101 && box[3] == 51);

    /* Off: everything passes straight through. */
    memset(&rt, 0, sizeof rt);
    gl_viewport_rt(5, 6, 7, 8);
    assert(fake_viewport[0] == 5 && fake_viewport[3] == 8);
    gl_get_integerv_rt(GL_VIEWPORT_, box);
    assert(box[0] == 5 && box[3] == 8);
    gl_line_width_rt(1.0f);
    assert(fake_line_width == 1.0f);

    puts("render resolution sizes, scaler choice and viewport/scissor wrappers passed");
    return 0;
}
