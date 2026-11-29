/* ── Texture filtering, mipmaps and HD packs ───────────────────────────────
 * Included by t2_hook.c. The game resolves its texture calls through
 * SDL_GL_GetProcAddress; texture_gl_proc() returns wrappers for them.
 *
 * video.anisotropy  off|2|4|8|16  Force anisotropic filtering on every
 *                   mipmapped texture, capped to the driver's maximum.
 * video.mipmaps     stock|quality quality: trilinear instead of bilinear, and
 *                   mip levels rebuilt from the base image in linear light
 *                   with an alpha-weighted [1 3 3 1] filter; alpha-tested
 *                   cutouts keep their coverage at distance.
 * texture.pack_dir  folder of <hash>.png (or .tga/.jpg) replacements, matched
 *                   by a 64-bit FNV-1a hash of the base level the game uploads.
 * texture.dump      1 writes each distinct base level to texture.dump_dir as
 *                   <hash>.png, so packs can be made from them.
 *
 * Only GL_TEXTURE_2D uploads of unsigned-byte ALPHA, LUMINANCE,
 * LUMINANCE_ALPHA, RGB, BGR, RGBA and BGRA data are touched; anything else
 * passes through unchanged. */

#define STB_IMAGE_STATIC
#define STB_IMAGE_IMPLEMENTATION
#define STBI_ONLY_PNG
#define STBI_ONLY_TGA
#define STBI_ONLY_JPEG
#define STBI_NO_LINEAR
#define STBI_NO_HDR
#include "third_party/stb/stb_image.h"
#include <dirent.h>
#include <strings.h>

#define TX_TEXTURE_2D 0x0DE1u
#define TX_TEXTURE_BINDING_2D 0x8069u
#define TX_MIN_FILTER 0x2801u
#define TX_NEAREST 0x2600
#define TX_LINEAR 0x2601
#define TX_NEAREST_MIPMAP_NEAREST 0x2700
#define TX_LINEAR_MIPMAP_NEAREST 0x2701
#define TX_NEAREST_MIPMAP_LINEAR 0x2702
#define TX_LINEAR_MIPMAP_LINEAR 0x2703
#define TX_MAX_ANISOTROPY 0x84FEu
#define TX_MAX_ANISOTROPY_LIMIT 0x84FFu
#define TX_UNSIGNED_BYTE 0x1401u
#define TX_ALPHA 0x1906u
#define TX_RGB 0x1907u
#define TX_RGBA 0x1908u
#define TX_LUMINANCE 0x1909u
#define TX_LUMINANCE_ALPHA 0x190Au
#define TX_BGR 0x80E0u
#define TX_BGRA 0x80E1u
#define TX_RGB8 0x8051
#define TX_RGBA8 0x8058
#define TX_UNPACK_ROW_LENGTH 0x0CF2u
#define TX_UNPACK_SKIP_ROWS 0x0CF3u
#define TX_UNPACK_SKIP_PIXELS 0x0CF4u
#define TX_UNPACK_ALIGNMENT 0x0CF5u
#define TX_PENDING_SLOTS 4
#define TX_ALPHA_REF 0.5f

typedef void (*tx_teximage_fn)(unsigned, int, int, int, int, int, unsigned, unsigned, const void *);
typedef void (*tx_texsubimage_fn)(unsigned, int, int, int, int, int, unsigned, unsigned, const void *);
typedef void (*tx_texparami_fn)(unsigned, unsigned, int);
typedef void (*tx_texparamf_fn)(unsigned, unsigned, float);

static struct {
    int init;
    float anisotropy;          /* requested; 0 = off */
    float anisotropy_max;      /* driver limit, queried on first use (-1 = unsupported) */
    int quality_mips;
    int dump;
    char pack_dir[4096], dump_dir[4096];
    struct tx_pack_entry { uint64_t hash; char ext[5]; } *pack;  /* sorted by hash */
    size_t pack_count;
    tx_teximage_fn tex_image;
    tx_texsubimage_fn tex_sub_image;
    tx_texparami_fn param_i;
    tx_texparamf_fn param_f;
    void (*get_integerv)(unsigned, int *);
    void (*get_floatv)(unsigned, float *);
    void (*pixel_store)(unsigned, int);
    /* GL names whose base level came from a pack: the game's own mip uploads
       and sub-image updates for them are dropped. */
    unsigned *replaced;
    size_t replaced_cap, replaced_count;
    uint64_t *dumped;
    size_t dumped_cap, dumped_count;
    struct tx_pending {
        unsigned name;
        int level, w, h, n, alpha_test;
        unsigned format, internal;
        float coverage;
        float *linear;          /* w*h*n, colour in linear light, alpha straight */
        unsigned age;
    } pending[TX_PENDING_SLOTS];
    unsigned clock;
    unsigned replaced_logged, sub_image_logged;
} tx;

/* ── Small helpers ─────────────────────────────────────────────────────── */

static int tx_channels(unsigned format) {
    switch (format) {
    case TX_ALPHA: case TX_LUMINANCE: return 1;
    case TX_LUMINANCE_ALPHA: return 2;
    case TX_RGB: case TX_BGR: return 3;
    case TX_RGBA: case TX_BGRA: return 4;
    default: return 0;
    }
}

/* Which channels are filtered as sRGB colour. Luminance textures are detail
   and modulation maps centred on mid grey, so they stay linear like alpha. */
static int tx_is_colour(unsigned format, int channel) {
    if (format == TX_RGB || format == TX_BGR) return 1;
    if (format == TX_RGBA || format == TX_BGRA) return channel < 3;
    return 0;
}

static int tx_alpha_channel(unsigned format) {
    switch (format) {
    case TX_ALPHA: return 0;
    case TX_LUMINANCE_ALPHA: return 1;
    case TX_RGBA: case TX_BGRA: return 3;
    default: return -1;
    }
}

static uint64_t tx_fnv(uint64_t hash, const void *data, size_t size) {
    const unsigned char *bytes = data;
    for (size_t i = 0; i < size; i++) hash = (hash ^ bytes[i]) * 0x100000001b3ULL;
    return hash;
}

/* Hash of the base level as tightly packed rows, with its size and format,
   so the same art hashes the same whatever the unpack state was. */
static uint64_t tx_hash(const unsigned char *packed, int w, int h, unsigned format) {
    uint32_t header[3] = {(uint32_t)w, (uint32_t)h, format};
    uint64_t hash = tx_fnv(0xcbf29ce484222325ULL, header, sizeof header);
    return tx_fnv(hash, packed, (size_t)w * h * tx_channels(format));
}

static float tx_to_linear[256];
static unsigned char tx_from_linear[4096];

static void tx_tables(void) {
    for (int i = 0; i < 256; i++) {
        float c = i / 255.0f;
        tx_to_linear[i] = c <= 0.04045f ? c / 12.92f : powf((c + 0.055f) / 1.055f, 2.4f);
    }
    for (int i = 0; i < 4096; i++) {
        float l = i / 4095.0f;
        float c = l <= 0.0031308f ? l * 12.92f : 1.055f * powf(l, 1.0f / 2.4f) - 0.055f;
        int v = (int)(c * 255.0f + 0.5f);
        tx_from_linear[i] = (unsigned char)(v < 0 ? 0 : v > 255 ? 255 : v);
    }
}

static unsigned char tx_encode(float value, int colour) {
    if (value <= 0.0f) return 0;
    if (value >= 1.0f) return 255;
    if (colour) return tx_from_linear[(int)(value * 4095.0f + 0.5f)];
    return (unsigned char)(value * 255.0f + 0.5f);
}

/* Copy the game's pixels into tight rows, honouring its unpack state. */
static unsigned char *tx_pack(const void *pixels, int w, int h, int n) {
    int alignment = 4, row_length = 0, skip_rows = 0, skip_pixels = 0;
    if (tx.get_integerv) {
        tx.get_integerv(TX_UNPACK_ALIGNMENT, &alignment);
        tx.get_integerv(TX_UNPACK_ROW_LENGTH, &row_length);
        tx.get_integerv(TX_UNPACK_SKIP_ROWS, &skip_rows);
        tx.get_integerv(TX_UNPACK_SKIP_PIXELS, &skip_pixels);
    }
    if (alignment < 1) alignment = 1;
    size_t row = (size_t)(row_length > 0 ? row_length : w) * n;
    size_t stride = (row + alignment - 1) / alignment * alignment;
    const unsigned char *source = (const unsigned char *)pixels + skip_rows * stride + (size_t)skip_pixels * n;
    unsigned char *packed = malloc((size_t)w * h * n);
    if (!packed) return NULL;
    for (int y = 0; y < h; y++) memcpy(packed + (size_t)y * w * n, source + y * stride, (size_t)w * n);
    return packed;
}

/* Upload tight rows with a known unpack state, then restore the game's. */
static void tx_upload(int level, int internal, int w, int h, unsigned format, const void *pixels) {
    int saved[4] = {4, 0, 0, 0};
    static const unsigned names[4] = {TX_UNPACK_ALIGNMENT, TX_UNPACK_ROW_LENGTH,
                                      TX_UNPACK_SKIP_ROWS, TX_UNPACK_SKIP_PIXELS};
    if (tx.get_integerv && tx.pixel_store) {
        for (int i = 0; i < 4; i++) tx.get_integerv(names[i], &saved[i]);
        tx.pixel_store(TX_UNPACK_ALIGNMENT, 1);
        for (int i = 1; i < 4; i++) tx.pixel_store(names[i], 0);
    }
    tx.tex_image(TX_TEXTURE_2D, level, internal, w, h, 0, format, TX_UNSIGNED_BYTE, pixels);
    if (tx.get_integerv && tx.pixel_store)
        for (int i = 0; i < 4; i++) tx.pixel_store(names[i], saved[i]);
}

static int tx_uniform(const unsigned char *packed, size_t pixels, int n) {
    for (size_t i = 1; i < pixels; i++)
        if (memcmp(packed, packed + i * n, (size_t)n)) return 0;
    return 1;
}

/* ── Mipmap generation ─────────────────────────────────────────────────── */

static float *tx_decode(const unsigned char *packed, int w, int h, int n, unsigned format) {
    float *linear = malloc((size_t)w * h * n * sizeof *linear);
    if (!linear) return NULL;
    for (int c = 0; c < n; c++) {
        int colour = tx_is_colour(format, c);
        for (size_t i = 0; i < (size_t)w * h; i++) {
            unsigned char v = packed[i * n + c];
            linear[i * n + c] = colour ? tx_to_linear[v] : v / 255.0f;
        }
    }
    return linear;
}

/* Half-size one axis with taps 1 3 3 1 (clamped at the edges). Colour is
   weighted by alpha, so transparent texels do not bleed dark fringes into
   cutouts; a fully transparent footprint falls back to the plain average. */
static float *tx_halve(const float *src, int sw, int sh, int n, int alpha, int *dw, int *dh) {
    static const float taps[4] = {0.125f, 0.375f, 0.375f, 0.125f};
    int w = sw > 1 ? sw / 2 : 1, h = sh > 1 ? sh / 2 : 1;
    float *dst = malloc((size_t)w * h * n * sizeof *dst);
    if (!dst) return NULL;
    for (int y = 0; y < h; y++) {
        for (int x = 0; x < w; x++) {
            float sum[4] = {0}, plain[4] = {0}, weight = 0.0f;
            for (int j = 0; j < (sh > 1 ? 4 : 1); j++) {
                int sy = sh > 1 ? 2 * y - 1 + j : y;
                sy = sy < 0 ? 0 : sy >= sh ? sh - 1 : sy;
                float wy = sh > 1 ? taps[j] : 1.0f;
                for (int i = 0; i < (sw > 1 ? 4 : 1); i++) {
                    int sx = sw > 1 ? 2 * x - 1 + i : x;
                    sx = sx < 0 ? 0 : sx >= sw ? sw - 1 : sx;
                    float wt = wy * (sw > 1 ? taps[i] : 1.0f);
                    const float *p = src + ((size_t)sy * sw + sx) * n;
                    float a = alpha >= 0 ? p[alpha] : 1.0f;
                    for (int c = 0; c < n; c++) {
                        plain[c] += wt * p[c];
                        sum[c] += wt * (c == alpha ? p[c] : p[c] * a);
                    }
                    weight += wt * a;
                }
            }
            float *out = dst + ((size_t)y * w + x) * n;
            for (int c = 0; c < n; c++)
                out[c] = c == alpha || alpha < 0 ? plain[c] : weight > 1e-6f ? sum[c] / weight : plain[c];
        }
    }
    *dw = w;
    *dh = h;
    return dst;
}

static float tx_coverage(const float *linear, size_t pixels, int n, int alpha, float scale) {
    size_t covered = 0;
    for (size_t i = 0; i < pixels; i++) covered += linear[i * n + alpha] * scale > TX_ALPHA_REF;
    return pixels ? (float)covered / pixels : 0.0f;
}

/* Mostly-binary alpha means the art is alpha-tested (trees, grates, fences)
   rather than blended. */
static int tx_alpha_tested(const float *linear, size_t pixels, int n, int alpha) {
    size_t soft = 0, clear = 0;
    for (size_t i = 0; i < pixels; i++) {
        float a = linear[i * n + alpha];
        if (a > 0.1f && a < 0.9f) soft++;
        else if (a <= 0.1f) clear++;
    }
    return clear > pixels / 50 && soft < pixels / 10;
}

/* Scale a level's alpha so as many texels pass the alpha test as in the base
   level (Castaño's coverage-preserving mipmaps). */
static void tx_keep_coverage(float *linear, size_t pixels, int n, int alpha, float target) {
    float low = 0.0f, high = 4.0f;
    for (int i = 0; i < 12; i++) {
        float scale = 0.5f * (low + high);
        if (tx_coverage(linear, pixels, n, alpha, scale) < target) low = scale;
        else high = scale;
    }
    float scale = high;  /* the smallest scale found that reaches the target */
    for (size_t i = 0; i < pixels; i++) {
        float a = linear[i * n + alpha] * scale;
        linear[i * n + alpha] = a > 1.0f ? 1.0f : a;
    }
}

static unsigned char *tx_encode_level(const float *linear, int w, int h, int n, unsigned format) {
    unsigned char *packed = malloc((size_t)w * h * n);
    if (!packed) return NULL;
    for (int c = 0; c < n; c++) {
        int colour = tx_is_colour(format, c);
        for (size_t i = 0; i < (size_t)w * h; i++) packed[i * n + c] = tx_encode(linear[i * n + c], colour);
    }
    return packed;
}

/* Upload levels first..last-needed of a chain whose base is linear (owned). */
static void tx_upload_chain(float *linear, int w, int h, int n, unsigned format, int internal,
                            int alpha_test, float coverage) {
    int alpha = tx_alpha_channel(format);
    for (int level = 1; w > 1 || h > 1; level++) {
        int nw, nh;
        float *next = tx_halve(linear, w, h, n, alpha, &nw, &nh);
        free(linear);
        if (!next) return;
        linear = next;
        w = nw;
        h = nh;
        if (alpha_test) tx_keep_coverage(linear, (size_t)w * h, n, alpha, coverage);
        unsigned char *packed = tx_encode_level(linear, w, h, n, format);
        if (packed) tx_upload(level, internal, w, h, format, packed);
        free(packed);
    }
    free(linear);
}

/* ── Packs and dumps ───────────────────────────────────────────────────── */

static int tx_hash_compare(const void *a, const void *b) {
    uint64_t x = ((const struct tx_pack_entry *)a)->hash, y = ((const struct tx_pack_entry *)b)->hash;
    return x < y ? -1 : x > y;
}

static int tx_parse_hash(const char *name, uint64_t *hash, char ext[5]) {
    uint64_t value = 0;
    for (int i = 0; i < 16; i++) {
        int c = tolower((unsigned char)name[i]), digit;
        if (c >= '0' && c <= '9') digit = c - '0';
        else if (c >= 'a' && c <= 'f') digit = c - 'a' + 10;
        else return 0;
        value = value << 4 | (uint64_t)digit;
    }
    const char *dot = name + 16;
    if (strcasecmp(dot, ".png") && strcasecmp(dot, ".tga") && strcasecmp(dot, ".jpg")) return 0;
    *hash = value;
    snprintf(ext, 5, "%s", dot);
    return 1;
}

static void tx_scan_pack(void) {
    DIR *dir = opendir(tx.pack_dir);
    if (!dir) {
        fprintf(stderr, "[t2_hook] Texture pack %s unavailable: %s\n", tx.pack_dir, strerror(errno));
        return;
    }
    size_t cap = 0;
    struct dirent *entry;
    while ((entry = readdir(dir))) {
        uint64_t hash;
        char ext[5];
        if (strlen(entry->d_name) != 20 || !tx_parse_hash(entry->d_name, &hash, ext)) continue;
        if (tx.pack_count == cap) {
            size_t grown = cap ? cap * 2 : 256;
            struct tx_pack_entry *entries = realloc(tx.pack, grown * sizeof *entries);
            if (!entries) break;
            tx.pack = entries;
            cap = grown;
        }
        tx.pack[tx.pack_count].hash = hash;
        memcpy(tx.pack[tx.pack_count].ext, ext, 5);
        tx.pack_count++;
    }
    closedir(dir);
    if (tx.pack_count) qsort(tx.pack, tx.pack_count, sizeof *tx.pack, tx_hash_compare);
    fprintf(stderr, "[t2_hook] Texture pack %s: %zu replacements\n", tx.pack_dir, tx.pack_count);
}

static const char *tx_pack_ext(uint64_t hash) {
    struct tx_pack_entry key = {hash, ""};
    const struct tx_pack_entry *found =
        tx.pack_count ? bsearch(&key, tx.pack, tx.pack_count, sizeof *tx.pack, tx_hash_compare) : NULL;
    return found ? found->ext : NULL;
}

static int tx_set_add(uint64_t **set, size_t *cap, size_t *count, uint64_t key) {
    for (size_t i = 0; i < *count; i++) if ((*set)[i] == key) return 0;
    if (*count == *cap) {
        size_t grown = *cap ? *cap * 2 : 256;
        uint64_t *items = realloc(*set, grown * sizeof *items);
        if (!items) return 0;
        *set = items;
        *cap = grown;
    }
    (*set)[(*count)++] = key;
    return 1;
}

static uint32_t tx_crc(uint32_t crc, const unsigned char *data, size_t size) {
    static uint32_t table[256];
    if (!table[1])
        for (uint32_t i = 0; i < 256; i++) {
            uint32_t c = i;
            for (int k = 0; k < 8; k++) c = c & 1 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
            table[i] = c;
        }
    crc = ~crc;
    for (size_t i = 0; i < size; i++) crc = table[(crc ^ data[i]) & 0xFF] ^ (crc >> 8);
    return ~crc;
}

static void tx_put32(unsigned char *out, uint32_t value) {
    out[0] = value >> 24; out[1] = value >> 16; out[2] = value >> 8; out[3] = value;
}

static void tx_chunk(FILE *file, const char *type, const unsigned char *data, size_t size) {
    unsigned char head[8];
    tx_put32(head, (uint32_t)size);
    memcpy(head + 4, type, 4);
    uint32_t crc = tx_crc(tx_crc(0, head + 4, 4), data, size);
    unsigned char tail[4];
    tx_put32(tail, crc);
    fwrite(head, 1, 8, file);
    if (size) fwrite(data, 1, size, file);
    fwrite(tail, 1, 4, file);
}

/* An uncompressed (stored-deflate) PNG: tiny code, and pack makers recompress. */
static int tx_write_png(const char *path, const unsigned char *packed, int w, int h, unsigned format) {
    int n = tx_channels(format);
    static const unsigned char colour_type[5] = {0, 0, 4, 2, 6};
    size_t row = (size_t)w * n + 1, raw_size = row * h;
    unsigned char *raw = malloc(raw_size);
    if (!raw) return 0;
    for (int y = 0; y < h; y++) {
        unsigned char *out = raw + y * row;
        const unsigned char *in = packed + (size_t)y * w * n;
        out[0] = 0;
        memcpy(out + 1, in, (size_t)w * n);
        if (format == TX_BGR || format == TX_BGRA)
            for (int x = 0; x < w; x++) {
                unsigned char t = out[1 + x * n];
                out[1 + x * n] = out[3 + x * n];
                out[3 + x * n] = t;
            }
    }
    size_t blocks = raw_size / 65535 + 1;
    size_t zsize = 2 + raw_size + blocks * 5 + 4;
    unsigned char *z = malloc(zsize);
    if (!z) { free(raw); return 0; }
    size_t at = 0, left = raw_size, offset = 0;
    z[at++] = 0x78; z[at++] = 0x01;
    uint32_t a = 1, b = 0;
    for (size_t i = 0; i < raw_size; i++) { a = (a + raw[i]) % 65521; b = (b + a) % 65521; }
    do {
        size_t take = left > 65535 ? 65535 : left;
        z[at++] = left == take;
        z[at++] = take & 0xFF; z[at++] = take >> 8;
        z[at++] = ~take & 0xFF; z[at++] = (~take >> 8) & 0xFF;
        memcpy(z + at, raw + offset, take);
        at += take; offset += take; left -= take;
    } while (left);
    tx_put32(z + at, b << 16 | a);
    at += 4;
    FILE *file = fopen(path, "wb");
    if (!file) { free(raw); free(z); return 0; }
    unsigned char ihdr[13];
    tx_put32(ihdr, (uint32_t)w);
    tx_put32(ihdr + 4, (uint32_t)h);
    ihdr[8] = 8;
    ihdr[9] = colour_type[n];
    ihdr[10] = ihdr[11] = ihdr[12] = 0;
    fwrite("\x89PNG\r\n\x1a\n", 1, 8, file);
    tx_chunk(file, "IHDR", ihdr, sizeof ihdr);
    tx_chunk(file, "IDAT", z, at);
    tx_chunk(file, "IEND", NULL, 0);
    int ok = fclose(file) == 0;
    free(raw);
    free(z);
    return ok;
}

static void tx_dump(uint64_t hash, const unsigned char *packed, int w, int h, unsigned format) {
    if (!tx_set_add(&tx.dumped, &tx.dumped_cap, &tx.dumped_count, hash)) return;
    char path[4200];
    snprintf(path, sizeof path, "%s/%016llx.png", tx.dump_dir, (unsigned long long)hash);
    if (access(path, F_OK) == 0) return;
    if (!tx_write_png(path, packed, w, h, format))
        fprintf(stderr, "[t2_hook] Texture dump failed: %s: %s\n", path, strerror(errno));
}

/* ── State for GL names ────────────────────────────────────────────────── */

static int tx_is_replaced(unsigned name) {
    for (size_t i = 0; i < tx.replaced_count; i++) if (tx.replaced[i] == name) return 1;
    return 0;
}

static void tx_set_replaced(unsigned name, int replaced) {
    for (size_t i = 0; i < tx.replaced_count; i++)
        if (tx.replaced[i] == name) {
            if (!replaced) tx.replaced[i] = tx.replaced[--tx.replaced_count];
            return;
        }
    if (!replaced) return;
    if (tx.replaced_count == tx.replaced_cap) {
        size_t grown = tx.replaced_cap ? tx.replaced_cap * 2 : 256;
        unsigned *items = realloc(tx.replaced, grown * sizeof *items);
        if (!items) return;
        tx.replaced = items;
        tx.replaced_cap = grown;
    }
    tx.replaced[tx.replaced_count++] = name;
}

static struct tx_pending *tx_find_pending(unsigned name) {
    for (int i = 0; i < TX_PENDING_SLOTS; i++)
        if (tx.pending[i].linear && tx.pending[i].name == name) return &tx.pending[i];
    return NULL;
}

static void tx_drop_pending(struct tx_pending *slot) {
    free(slot->linear);
    memset(slot, 0, sizeof *slot);
}

static struct tx_pending *tx_new_pending(unsigned name) {
    struct tx_pending *slot = tx_find_pending(name), *oldest = &tx.pending[0];
    if (slot) { tx_drop_pending(slot); return slot; }
    for (int i = 0; i < TX_PENDING_SLOTS; i++) {
        if (!tx.pending[i].linear) return &tx.pending[i];
        if (tx.pending[i].age < oldest->age) oldest = &tx.pending[i];
    }
    tx_drop_pending(oldest);
    return oldest;
}

static unsigned tx_bound(void) {
    int name = 0;
    if (tx.get_integerv) tx.get_integerv(TX_TEXTURE_BINDING_2D, &name);
    return (unsigned)name;
}

/* ── Wrappers ──────────────────────────────────────────────────────────── */

/* Replace the base level from the pack. Returns 1 when it was replaced. */
static int tx_replace(uint64_t hash, unsigned name, int w, int h, unsigned format) {
    const char *ext = tx_pack_ext(hash);
    if (!ext) return 0;
    char path[4200];
    snprintf(path, sizeof path, "%s/%016llx%s", tx.pack_dir, (unsigned long long)hash, ext);
    int alpha = tx_alpha_channel(format) >= 0;
    unsigned upload_format = alpha ? TX_RGBA : TX_RGB;
    int rw, rh, comp, n = alpha ? 4 : 3;
    unsigned char *image = stbi_load(path, &rw, &rh, &comp, n);
    if (!image) {
        fprintf(stderr, "[t2_hook] Texture %s unreadable: %s\n", path, stbi_failure_reason());
        return 0;
    }
    if ((long long)rw * h != (long long)rh * w || rw < w || rw > 8192) {
        fprintf(stderr, "[t2_hook] Texture %s is %dx%d; it must keep the %dx%d aspect ratio\n",
                path, rw, rh, w, h);
        stbi_image_free(image);
        return 0;
    }
    int internal = alpha ? TX_RGBA8 : TX_RGB8;
    tx_upload(0, internal, rw, rh, upload_format, image);
    float *linear = tx_decode(image, rw, rh, n, upload_format);
    int alpha_test = 0;
    float coverage = 0.0f;
    if (linear && alpha && tx_alpha_tested(linear, (size_t)rw * rh, n, 3)) {
        alpha_test = 1;
        coverage = tx_coverage(linear, (size_t)rw * rh, n, 3, 1.0f);
    }
    stbi_image_free(image);
    if (linear) tx_upload_chain(linear, rw, rh, n, upload_format, internal, alpha_test, coverage);
    tx_set_replaced(name, 1);
    if (tx.replaced_logged++ < 8 || getenv("T2LAUNCH_TEXTURE_TRACE"))
        fprintf(stderr, "[t2_hook] Texture %016llx replaced (%dx%d -> %dx%d)\n",
                (unsigned long long)hash, w, h, rw, rh);
    return 1;
}

static void tx_tex_image(unsigned target, int level, int internal, int w, int h, int border,
                         unsigned format, unsigned type, const void *pixels) {
    int n = tx_channels(format);
    if (target != TX_TEXTURE_2D || type != TX_UNSIGNED_BYTE || !n || !pixels || border || w < 1 || h < 1) {
        if (target == TX_TEXTURE_2D && level == 0) {
            unsigned name = tx_bound();
            tx_set_replaced(name, 0);
            struct tx_pending *slot = tx_find_pending(name);
            if (slot) tx_drop_pending(slot);
        }
        tx.tex_image(target, level, internal, w, h, border, format, type, pixels);
        return;
    }
    unsigned name = tx_bound();
    if (level == 0) {
        tx_set_replaced(name, 0);
        struct tx_pending *old = tx_find_pending(name);
        if (old) tx_drop_pending(old);
        int want_hash = tx.pack_count || tx.dump;
        unsigned char *packed = (want_hash || tx.quality_mips) ? tx_pack(pixels, w, h, n) : NULL;
        if (packed && want_hash && !tx_uniform(packed, (size_t)w * h, n)) {
            uint64_t hash = tx_hash(packed, w, h, format);
            if (tx.dump) tx_dump(hash, packed, w, h, format);
            if (format != TX_ALPHA && tx_replace(hash, name, w, h, format)) {
                free(packed);
                return;
            }
        }
        tx.tex_image(target, level, internal, w, h, border, format, type, pixels);
        if (packed && tx.quality_mips && (w > 1 || h > 1)) {
            struct tx_pending *slot = tx_new_pending(name);
            slot->linear = tx_decode(packed, w, h, n, format);
            if (slot->linear) {
                int alpha = tx_alpha_channel(format);
                slot->name = name;
                slot->level = 0;
                slot->w = w; slot->h = h; slot->n = n;
                slot->format = format;
                slot->internal = (unsigned)internal;
                slot->age = ++tx.clock;
                slot->alpha_test = alpha >= 0 && tx_alpha_tested(slot->linear, (size_t)w * h, n, alpha);
                slot->coverage = slot->alpha_test ? tx_coverage(slot->linear, (size_t)w * h, n, alpha, 1.0f) : 0.0f;
            }
        }
        free(packed);
        return;
    }
    if (tx_is_replaced(name)) return;  /* the pack's own chain is already uploaded */
    struct tx_pending *slot = tx_find_pending(name);
    int expect_w = slot ? (slot->w > 1 ? slot->w / 2 : 1) : 0, expect_h = slot ? (slot->h > 1 ? slot->h / 2 : 1) : 0;
    if (!slot || level != slot->level + 1 || w != expect_w || h != expect_h ||
        format != slot->format || n != slot->n) {
        if (slot) tx_drop_pending(slot);
        tx.tex_image(target, level, internal, w, h, border, format, type, pixels);
        return;
    }
    int nw, nh;
    float *next = tx_halve(slot->linear, slot->w, slot->h, n, tx_alpha_channel(format), &nw, &nh);
    if (!next) {
        tx_drop_pending(slot);
        tx.tex_image(target, level, internal, w, h, border, format, type, pixels);
        return;
    }
    if (slot->alpha_test) tx_keep_coverage(next, (size_t)nw * nh, n, tx_alpha_channel(format), slot->coverage);
    unsigned char *packed = tx_encode_level(next, nw, nh, n, format);
    if (packed) tx_upload(level, internal, nw, nh, format, packed);
    else tx.tex_image(target, level, internal, w, h, border, format, type, pixels);
    free(packed);
    free(slot->linear);
    slot->linear = next;
    slot->w = nw;
    slot->h = nh;
    slot->level = level;
    slot->age = ++tx.clock;
    if (nw == 1 && nh == 1) tx_drop_pending(slot);
}

static void tx_tex_sub_image(unsigned target, int level, int x, int y, int w, int h,
                             unsigned format, unsigned type, const void *pixels) {
    if (target == TX_TEXTURE_2D && tx.replaced_count && tx_is_replaced(tx_bound())) {
        if (tx.sub_image_logged++ < 4)
            fprintf(stderr, "[t2_hook] Ignored an update to a replaced texture\n");
        return;
    }
    tx.tex_sub_image(target, level, x, y, w, h, format, type, pixels);
}

static float tx_anisotropy_now(void) {
    if (tx.anisotropy <= 1.0f) return 0.0f;
    if (tx.anisotropy_max == 0.0f) {
        float limit = 0.0f;
        if (tx.get_floatv) tx.get_floatv(TX_MAX_ANISOTROPY_LIMIT, &limit);
        tx.anisotropy_max = limit >= 1.0f ? limit : -1.0f;
        if (limit >= 1.0f)
            fprintf(stderr, "[t2_hook] Anisotropic filtering %gx (driver maximum %gx)\n",
                    (double)(tx.anisotropy < limit ? tx.anisotropy : limit), (double)limit);
        else
            fprintf(stderr, "[t2_hook] Anisotropic filtering unavailable on this driver\n");
    }
    if (tx.anisotropy_max < 0.0f) return 0.0f;
    return tx.anisotropy < tx.anisotropy_max ? tx.anisotropy : tx.anisotropy_max;
}

static int tx_is_mip_filter(int filter) {
    return filter >= TX_NEAREST_MIPMAP_NEAREST && filter <= TX_LINEAR_MIPMAP_LINEAR;
}

/* Apply the min filter the game asked for, upgraded, with anisotropy to match. */
static void tx_min_filter(unsigned target, int filter) {
    if (tx.quality_mips && filter == TX_LINEAR_MIPMAP_NEAREST) filter = TX_LINEAR_MIPMAP_LINEAR;
    tx.param_i(target, TX_MIN_FILTER, filter);
    float level = tx_anisotropy_now();
    if (level > 0.0f && tx.param_f) tx.param_f(target, TX_MAX_ANISOTROPY, tx_is_mip_filter(filter) ? level : 1.0f);
}

static void tx_tex_parameter_i(unsigned target, unsigned pname, int param) {
    if (target == TX_TEXTURE_2D && pname == TX_MIN_FILTER) { tx_min_filter(target, param); return; }
    if (target == TX_TEXTURE_2D && pname == TX_MAX_ANISOTROPY && tx_anisotropy_now() > 0.0f) return;
    tx.param_i(target, pname, param);
}

static void tx_tex_parameter_f(unsigned target, unsigned pname, float param) {
    if (target == TX_TEXTURE_2D && pname == TX_MIN_FILTER && tx.param_i) { tx_min_filter(target, (int)param); return; }
    if (target == TX_TEXTURE_2D && pname == TX_MAX_ANISOTROPY && tx_anisotropy_now() > 0.0f) return;
    tx.param_f(target, pname, param);
}

static void tx_configure(void *(*get_proc)(const char *)) {
    tx.init = 1;
    const char *value = hook_option_str("video.anisotropy");
    tx.anisotropy = value ? (float)atof(value) : 0.0f;   /* "off" reads as 0 */
    value = hook_option_str("video.mipmaps");
    tx.quality_mips = value && strcmp(value, "quality") == 0;
    tx.dump = hook_option_bool("texture.dump");
    value = hook_option_str("texture.pack_dir");
    if (value && value[0]) {
        if (value[0] == '/') snprintf(tx.pack_dir, sizeof tx.pack_dir, "%s", value);
        else game_path(tx.pack_dir, sizeof tx.pack_dir, value);
    }
    value = hook_option_str("texture.dump_dir");
    if (tx.dump) {
        if (value && value[0] == '/') snprintf(tx.dump_dir, sizeof tx.dump_dir, "%s", value);
        else game_path(tx.dump_dir, sizeof tx.dump_dir, value && value[0] ? value : "texture-dump");
        if (mkdir(tx.dump_dir, 0755) && errno != EEXIST) {
            fprintf(stderr, "[t2_hook] Texture dump folder %s unavailable: %s\n", tx.dump_dir, strerror(errno));
            tx.dump = 0;
        } else {
            fprintf(stderr, "[t2_hook] Dumping textures to %s\n", tx.dump_dir);
        }
    }
    if (tx.pack_dir[0]) tx_scan_pack();
    if (tx.quality_mips || tx.pack_count || tx.dump) tx_tables();
    *(void **)&tx.get_integerv = get_proc("glGetIntegerv");
    *(void **)&tx.get_floatv = get_proc("glGetFloatv");
    *(void **)&tx.pixel_store = get_proc("glPixelStorei");
    if (tx.quality_mips) fprintf(stderr, "[t2_hook] Quality mipmaps and trilinear filtering on\n");
}

/* A wrapper for a texture entry point, or NULL to keep the original. */
static void *texture_gl_proc(const char *proc, void *address, void *(*get_proc)(const char *)) {
    if (!address) return NULL;
    if (!tx.init) tx_configure(get_proc);
    int uploads = tx.quality_mips || tx.pack_count || tx.dump;
    int params = tx.quality_mips || tx.anisotropy > 1.0f;
    if (uploads && strcmp(proc, "glTexImage2D") == 0) {
        tx.tex_image = (tx_teximage_fn)address;
        return (void *)tx_tex_image;
    }
    if (tx.pack_count && strcmp(proc, "glTexSubImage2D") == 0) {
        tx.tex_sub_image = (tx_texsubimage_fn)address;
        return (void *)tx_tex_sub_image;
    }
    if (params && strcmp(proc, "glTexParameteri") == 0) {
        tx.param_i = (tx_texparami_fn)address;
        if (!tx.param_f) *(void **)&tx.param_f = get_proc("glTexParameterf");
        return (void *)tx_tex_parameter_i;
    }
    if (params && strcmp(proc, "glTexParameterf") == 0) {
        tx.param_f = (tx_texparamf_fn)address;
        if (!tx.param_i) *(void **)&tx.param_i = get_proc("glTexParameteri");
        return (void *)tx_tex_parameter_f;
    }
    return NULL;
}
