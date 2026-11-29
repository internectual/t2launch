/* Offline checks for t2_textures.h with a fake GL. */
#define _GNU_SOURCE
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <stdint.h>
#include <unistd.h>
#include <errno.h>
#include <ctype.h>
#include <math.h>
#include <sys/stat.h>
#include <assert.h>
static char opt_aniso[16] = "off", opt_mips[16] = "stock", opt_dump[4] = "0", opt_pack[512] = "", opt_dumpdir[512] = "";
static const char *hook_option_str(const char *key) {
    if (!strcmp(key, "video.anisotropy")) return opt_aniso;
    if (!strcmp(key, "video.mipmaps")) return opt_mips;
    if (!strcmp(key, "texture.dump")) return opt_dump;
    if (!strcmp(key, "texture.pack_dir")) return opt_pack;
    if (!strcmp(key, "texture.dump_dir")) return opt_dumpdir;
    return "";
}
static int hook_option_bool(const char *key) { return atoi(hook_option_str(key)); }
static const char *game_path(char *b, size_t n, const char *rel) { snprintf(b, n, "/tmp/%s", rel); return b; }
#include "../t2_textures.h"

static int bound = 7, unpack_align = 4;
static struct { int level, internal, w, h; unsigned format; unsigned char px[64]; } uploads[32];
static int upload_count, last_min = -1; static float last_aniso = -1;
static void f_teximage(unsigned t, int level, int internal, int w, int h, int b, unsigned f, unsigned ty, const void *p) {
    (void)t; (void)b; (void)ty;
    uploads[upload_count].level = level; uploads[upload_count].internal = internal;
    uploads[upload_count].w = w; uploads[upload_count].h = h; uploads[upload_count].format = f;
    size_t sz = (size_t)w * h * tx_channels(f); if (sz > 64) sz = 64; memcpy(uploads[upload_count].px, p, sz);
    upload_count++;
}
static void f_sub(unsigned t, int l, int x, int y, int w, int h, unsigned f, unsigned ty, const void *p) { (void)t;(void)l;(void)x;(void)y;(void)w;(void)h;(void)f;(void)ty;(void)p; upload_count += 100; }
static void f_pi(unsigned t, unsigned p, int v) { (void)t; if (p == TX_MIN_FILTER) last_min = v; }
static void f_pf(unsigned t, unsigned p, float v) { (void)t; if (p == TX_MAX_ANISOTROPY) last_aniso = v; }
static void f_geti(unsigned p, int *v) { *v = p == TX_TEXTURE_BINDING_2D ? bound : p == TX_UNPACK_ALIGNMENT ? unpack_align : 0; }
static void f_getf(unsigned p, float *v) { *v = p == TX_MAX_ANISOTROPY_LIMIT ? 8.0f : 0; }
static void f_store(unsigned p, int v) { if (p == TX_UNPACK_ALIGNMENT) unpack_align = v; }
static void *fake_proc(const char *n) {
    if (!strcmp(n, "glGetIntegerv")) return (void *)f_geti;
    if (!strcmp(n, "glGetFloatv")) return (void *)f_getf;
    if (!strcmp(n, "glPixelStorei")) return (void *)f_store;
    if (!strcmp(n, "glTexParameterf")) return (void *)f_pf;
    if (!strcmp(n, "glTexParameteri")) return (void *)f_pi;
    return NULL;
}
static void reset(void) { for (int i = 0; i < TX_PENDING_SLOTS; i++) free(tx.pending[i].linear); free(tx.pack); free(tx.replaced); free(tx.dumped); memset(&tx, 0, sizeof tx); upload_count = 0; }

int main(void) {
    setvbuf(stdout, NULL, _IONBF, 0);
    /* Anisotropy capped to the driver; non-mip filters get 1x. */
    strcpy(opt_aniso, "16"); strcpy(opt_mips, "quality");
    tx_teximage_fn ti = (tx_teximage_fn)texture_gl_proc("glTexImage2D", (void *)f_teximage, fake_proc);
    tx_texparami_fn pi = (tx_texparami_fn)texture_gl_proc("glTexParameteri", (void *)f_pi, fake_proc);
    assert(ti && pi);
    assert(!texture_gl_proc("glTexSubImage2D", (void *)f_sub, fake_proc));
    pi(TX_TEXTURE_2D, TX_MIN_FILTER, TX_LINEAR_MIPMAP_NEAREST);
    assert(last_min == TX_LINEAR_MIPMAP_LINEAR && last_aniso == 8.0f);
    pi(TX_TEXTURE_2D, TX_MIN_FILTER, TX_LINEAR);
    assert(last_min == TX_LINEAR && last_aniso == 1.0f);

    /* Quality mips: a 4x4 black/white RGB checker gives sRGB mid-grey (188), not 127. */
    unsigned char checker[4 * 4 * 3];
    for (int i = 0; i < 16; i++) memset(checker + i * 3, ((i % 4) + (i / 4)) % 2 ? 255 : 0, 3);
    ti(TX_TEXTURE_2D, 0, 3, 4, 4, 0, TX_RGB, TX_UNSIGNED_BYTE, checker);
    unsigned char box[16]; memset(box, 127, sizeof box);  /* 2x2 RGB rows pad to 4 bytes */
    ti(TX_TEXTURE_2D, 1, 3, 2, 2, 0, TX_RGB, TX_UNSIGNED_BYTE, box);
    assert(upload_count == 2 && uploads[1].level == 1 && uploads[1].w == 2);
    printf("checker mip texel %d\n", uploads[1].px[0]);
    assert(uploads[1].px[0] > 180 && uploads[1].px[0] < 195);
    assert(unpack_align == 4);  /* restored */

    /* Alpha-tested 8x8 cutout keeps coverage across mips. */
    unsigned char cut[8 * 8 * 4];
    for (int i = 0; i < 64; i++) { cut[i*4] = cut[i*4+1] = cut[i*4+2] = 200; cut[i*4+3] = (i % 8 == 3 || i % 8 == 4 || i / 8 == 3) ? 255 : 0; }
    upload_count = 0; bound = 9;
    ti(TX_TEXTURE_2D, 0, 4, 8, 8, 0, TX_RGBA, TX_UNSIGNED_BYTE, cut);
    unsigned char dummy[64 * 4] = {0};
    ti(TX_TEXTURE_2D, 1, 4, 4, 4, 0, TX_RGBA, TX_UNSIGNED_BYTE, dummy);
    ti(TX_TEXTURE_2D, 2, 4, 2, 2, 0, TX_RGBA, TX_UNSIGNED_BYTE, dummy);
    int covered = 0; for (int i = 0; i < 4; i++) covered += uploads[2].px[i*4+3] > 127;
    printf("2x2 coverage %d/4 (base 22/64)\n", covered);
    assert(covered >= 1);
    assert(uploads[1].px[0] == 200);  /* colour not darkened by transparent texels */

    /* Dump, then replace from a pack made of the dump. */
    reset(); strcpy(opt_aniso, "off"); strcpy(opt_mips, "stock"); strcpy(opt_dump, "1");
    strcpy(opt_dumpdir, "/tmp/tx_test_dump"); system("rm -rf /tmp/tx_test_dump");
    ti = (tx_teximage_fn)texture_gl_proc("glTexImage2D", (void *)f_teximage, fake_proc);
    assert(ti);
    ti(TX_TEXTURE_2D, 0, 3, 4, 4, 0, TX_RGB, TX_UNSIGNED_BYTE, checker);
    uint64_t hash = tx_hash(checker, 4, 4, TX_RGB);
    char path[256]; snprintf(path, sizeof path, "/tmp/tx_test_dump/%016llx.png", (unsigned long long)hash);
    int w, h, c; unsigned char *back = stbi_load(path, &w, &h, &c, 3);
    assert(back && w == 4 && h == 4 && !memcmp(back, checker, sizeof checker)); stbi_image_free(back);
    printf("dump ok %s\n", path);
    /* A pack image: the dump itself (same size, allowed). */
    reset(); strcpy(opt_dump, "0"); strcpy(opt_pack, "/tmp/tx_test_dump");
    ti = (tx_teximage_fn)texture_gl_proc("glTexImage2D", (void *)f_teximage, fake_proc);
    tx_texsubimage_fn ts = (tx_texsubimage_fn)texture_gl_proc("glTexSubImage2D", (void *)f_sub, fake_proc);
    assert(ti && ts && tx.pack_count == 1);
    bound = 11;
    ti(TX_TEXTURE_2D, 0, 3, 4, 4, 0, TX_RGB, TX_UNSIGNED_BYTE, checker);
    printf("replacement uploads %d\n", upload_count);
    assert(upload_count == 3 && uploads[0].internal == TX_RGB8 && uploads[2].w == 1);
    ti(TX_TEXTURE_2D, 1, 3, 2, 2, 0, TX_RGB, TX_UNSIGNED_BYTE, box);  /* game's own mip: dropped */
    ts(TX_TEXTURE_2D, 0, 0, 0, 1, 1, TX_RGB, TX_UNSIGNED_BYTE, box);  /* dropped */
    assert(upload_count == 3);
    /* A new base level on the same name clears the replacement. */
    ti(TX_TEXTURE_2D, 0, 3, 2, 2, 0, TX_RGB, TX_UNSIGNED_BYTE, box);
    ti(TX_TEXTURE_2D, 1, 3, 1, 1, 0, TX_RGB, TX_UNSIGNED_BYTE, box);
    assert(upload_count == 5);
    reset();
    puts("texture tests passed");
    return 0;
}
