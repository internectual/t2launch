/* t2_openal: the Loki OpenAL interface Tribes 2 expects, on top of the host's
 * OpenAL Soft (libopenal.so.1).
 *
 * The client loads its audio library with dlopen("./libopenal.so.0") and binds
 * every function with dlsym (platformLinux/lokiOpenAL.cc). With
 * T2LAUNCH_AUDIO_BACKEND=openal, t2_realign.so redirects that dlopen here, so the
 * game folder is left alone. What differs from OpenAL Soft, and what this file
 * does about it:
 *
 *  - alcOpenDevice gets a Loki configuration string, "'( (sampling-rate N ))".
 *    It opens T2LAUNCH_OPENAL_DEVICE (or the default device) and remembers N,
 *    the rate the game decodes music at.
 *  - alcCreateContext gets Loki attributes (0x100 frequency, 0x101 refresh).
 *    They are dropped, so OpenAL Soft runs at the device's own rate; set
 *    T2LAUNCH_OPENAL_FREQUENCY to force one.
 *  - Source and listener gains are set with AL_GAIN_LINEAR_LOKI (0x20000),
 *    which becomes AL_GAIN. OpenAL Soft applies gain to relative (2D) sources,
 *    so the volume sliders work without t2_realign's Loki-only volume fix.
 *  - AL_STREAMING (0x1008, a Loki source flag) is remembered and ignored.
 *  - Music: alBufferDataWithCallback_LOKI (found through alGetProcAddress)
 *    marks a buffer whose samples come from a game callback (the SMPEG MP3
 *    decoder). A source given such a buffer is fed by a streaming thread
 *    through alSourceQueueBuffers.
 *  - alBufferi_LOKI sets a buffer's channels or rate for that callback.
 *  - Voice: alCapture*_EXT run on alcCaptureOpenDevice, with
 *    T2LAUNCH_AUDIO_INPUT, T2LAUNCH_MIC_GAIN and T2LAUNCH_MIC_GATE (the same
 *    noise gate as t2_oss.so).
 *  - Devices: OpenAL Soft is asked for its PulseAudio backend first
 *    (ALSOFT_DRIVERS, unless already set), so T2LAUNCH_AUDIO_OUTPUT / _INPUT
 *    sink and source names apply through PULSE_SINK / PULSE_SOURCE. The
 *    hook's in-game device lists call t2_openal_reopen(), which moves the
 *    output with ALC_SOFT_reopen_device and reopens the microphone.
 *  - alcGetError and alcGetCurrentContext take no device in Loki's ALC.
 *  - alHint, alBufferAppendData, alcUpdateContext, alcGetErrorString and the
 *    ALUT calls are bound but never called by the client; they are safe stubs
 *    or simple mappings.
 *
 * T2LAUNCH_OPENAL_TRACE=1 logs device setup and streaming. */
#define _GNU_SOURCE
#include <dlfcn.h>
#include <pthread.h>
#include <stdint.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <time.h>
#include <unistd.h>

typedef char ALboolean;
typedef char ALchar;
typedef unsigned char ALubyte;
typedef short ALshort;
typedef int ALint;
typedef unsigned int ALuint;
typedef int ALsizei;
typedef int ALenum;
typedef float ALfloat;
typedef double ALdouble;
typedef void ALvoid;
typedef struct ALCdevice ALCdevice;
typedef struct ALCcontext ALCcontext;
typedef int ALCint;
typedef int ALCenum;
typedef char ALCboolean;
typedef int ALCsizei;
typedef char ALCchar;

#define EXPORT __attribute__((visibility("default")))

#define AL_FALSE 0
#define AL_TRUE 1
#define AL_NO_ERROR 0
#define AL_INVALID_NAME 0xA001
#define AL_INVALID_ENUM 0xA002
#define AL_INVALID_VALUE 0xA003
#define AL_SOURCE_RELATIVE 0x202
#define AL_LOOPING 0x1007
#define AL_BUFFER 0x1009
#define AL_GAIN 0x100A
#define AL_SOURCE_STATE 0x1010
#define AL_INITIAL 0x1011
#define AL_PLAYING 0x1012
#define AL_PAUSED 0x1013
#define AL_STOPPED 0x1014
#define AL_BUFFERS_QUEUED 0x1015
#define AL_BUFFERS_PROCESSED 0x1016
#define AL_FORMAT_MONO8 0x1100
#define AL_FORMAT_MONO16 0x1101
#define AL_FORMAT_STEREO8 0x1102
#define AL_FORMAT_STEREO16 0x1103
#define AL_FREQUENCY 0x2001
#define AL_BITS 0x2002
#define AL_CHANNELS 0x2003
#define AL_SIZE 0x2004
#define ALC_FREQUENCY 0x1007
#define ALC_REFRESH 0x1008
#define ALC_CAPTURE_SAMPLES 0x312

/* Loki-only values. */
#define LOKI_ALC_FREQUENCY 0x100
#define LOKI_ALC_REFRESH 0x101
#define LOKI_ALC_SYNC 0x102
#define LOKI_AL_STREAMING 0x1008
#define LOKI_AL_GAIN_LINEAR 0x20000

static int trace;
#define TRACE(...) do { if (trace) fprintf(stderr, "[t2_openal] " __VA_ARGS__); } while (0)

/* ── The host library ─────────────────────────────────────────────────── */

#define SOFT_FUNCTIONS(X) \
    X(void, alEnable, (ALenum)) \
    X(void, alDisable, (ALenum)) \
    X(ALboolean, alIsEnabled, (ALenum)) \
    X(ALboolean, alGetBoolean, (ALenum)) \
    X(ALint, alGetInteger, (ALenum)) \
    X(ALfloat, alGetFloat, (ALenum)) \
    X(ALdouble, alGetDouble, (ALenum)) \
    X(void, alGetBooleanv, (ALenum, ALboolean *)) \
    X(void, alGetIntegerv, (ALenum, ALint *)) \
    X(void, alGetFloatv, (ALenum, ALfloat *)) \
    X(void, alGetDoublev, (ALenum, ALdouble *)) \
    X(const ALchar *, alGetString, (ALenum)) \
    X(ALenum, alGetError, (void)) \
    X(ALboolean, alIsExtensionPresent, (const ALchar *)) \
    X(void *, alGetProcAddress, (const ALchar *)) \
    X(ALenum, alGetEnumValue, (const ALchar *)) \
    X(void, alDistanceModel, (ALenum)) \
    X(void, alListenerf, (ALenum, ALfloat)) \
    X(void, alListener3f, (ALenum, ALfloat, ALfloat, ALfloat)) \
    X(void, alListenerfv, (ALenum, const ALfloat *)) \
    X(void, alListeneri, (ALenum, ALint)) \
    X(void, alGetListenerf, (ALenum, ALfloat *)) \
    X(void, alGetListenerfv, (ALenum, ALfloat *)) \
    X(void, alGetListeneri, (ALenum, ALint *)) \
    X(void, alGetListeneriv, (ALenum, ALint *)) \
    X(void, alGenSources, (ALsizei, ALuint *)) \
    X(void, alDeleteSources, (ALsizei, const ALuint *)) \
    X(ALboolean, alIsSource, (ALuint)) \
    X(void, alSourcef, (ALuint, ALenum, ALfloat)) \
    X(void, alSource3f, (ALuint, ALenum, ALfloat, ALfloat, ALfloat)) \
    X(void, alSourcefv, (ALuint, ALenum, const ALfloat *)) \
    X(void, alSourcei, (ALuint, ALenum, ALint)) \
    X(void, alGetSourcef, (ALuint, ALenum, ALfloat *)) \
    X(void, alGetSourcefv, (ALuint, ALenum, ALfloat *)) \
    X(void, alGetSourcei, (ALuint, ALenum, ALint *)) \
    X(void, alSourcePlay, (ALuint)) \
    X(void, alSourceStop, (ALuint)) \
    X(void, alSourcePause, (ALuint)) \
    X(void, alSourceRewind, (ALuint)) \
    X(void, alSourceQueueBuffers, (ALuint, ALsizei, const ALuint *)) \
    X(void, alSourceUnqueueBuffers, (ALuint, ALsizei, ALuint *)) \
    X(void, alGenBuffers, (ALsizei, ALuint *)) \
    X(void, alDeleteBuffers, (ALsizei, const ALuint *)) \
    X(ALboolean, alIsBuffer, (ALuint)) \
    X(void, alBufferData, (ALuint, ALenum, const ALvoid *, ALsizei, ALsizei)) \
    X(void, alGetBufferf, (ALuint, ALenum, ALfloat *)) \
    X(void, alGetBufferi, (ALuint, ALenum, ALint *)) \
    X(ALCdevice *, alcOpenDevice, (const ALCchar *)) \
    X(ALCboolean, alcCloseDevice, (ALCdevice *)) \
    X(ALCcontext *, alcCreateContext, (ALCdevice *, const ALCint *)) \
    X(ALCboolean, alcMakeContextCurrent, (ALCcontext *)) \
    X(void, alcProcessContext, (ALCcontext *)) \
    X(void, alcDestroyContext, (ALCcontext *)) \
    X(ALCcontext *, alcGetCurrentContext, (void)) \
    X(ALCdevice *, alcGetContextsDevice, (ALCcontext *)) \
    X(ALCenum, alcGetError, (ALCdevice *)) \
    X(const ALCchar *, alcGetString, (ALCdevice *, ALCenum)) \
    X(ALCdevice *, alcCaptureOpenDevice, (const ALCchar *, ALCuint_t, ALCenum, ALCsizei)) \
    X(ALCboolean, alcCaptureCloseDevice, (ALCdevice *)) \
    X(void, alcCaptureStart, (ALCdevice *)) \
    X(void, alcCaptureStop, (ALCdevice *)) \
    X(void, alcCaptureSamples, (ALCdevice *, ALCvoid_t *, ALCsizei)) \
    X(void, alcGetIntegerv, (ALCdevice *, ALCenum, ALCsizei, ALCint *)) \
    X(void *, alcGetProcAddress, (ALCdevice *, const ALCchar *)) \
    X(ALCboolean, alcIsExtensionPresent, (ALCdevice *, const ALCchar *))

typedef unsigned int ALCuint_t;
typedef void ALCvoid_t;

static struct {
#define DECLARE(ret, name, args) ret (*name) args;
    SOFT_FUNCTIONS(DECLARE)
#undef DECLARE
} soft;
static int soft_ready;

static int env_on(const char *name) {
    const char *value = getenv(name);
    return value && value[0] && strcmp(value, "0") != 0;
}

static const char *env_text(const char *name) {
    const char *value = getenv(name);
    return value && value[0] ? value : NULL;
}

/* T2LAUNCH_AUDIO_OUTPUT / _INPUT hold PulseAudio sink and source names (the
   launcher and the in-game lists take them from pactl). OpenAL Soft's
   PulseAudio backend opens the default device, which libpulse takes from
   PULSE_SINK / PULSE_SOURCE when it connects, so set those before each open.
   "*" or blank means the server's default. */
static void route_device(const char *setting, const char *pulse, int overwrite) {
    const char *value = env_text(setting);
    if (value && strcmp(value, "*") != 0) setenv(pulse, value, overwrite);
    else if (overwrite) unsetenv(pulse);
}

static void route_devices(int overwrite) {
    route_device("T2LAUNCH_AUDIO_OUTPUT", "PULSE_SINK", overwrite);
    route_device("T2LAUNCH_AUDIO_INPUT", "PULSE_SOURCE", overwrite);
}

__attribute__((constructor)) static void load_soft(void) {
    trace = env_on("T2LAUNCH_OPENAL_TRACE");
    /* Prefer the PulseAudio backend (PipeWire serves it too) so device names
       route; the trailing comma lets OpenAL Soft fall back to the others. */
    setenv("ALSOFT_DRIVERS", "pulse,", 0);
    route_devices(0);
    const char *path = env_text("T2LAUNCH_OPENAL_LIBRARY");
    void *library = dlopen(path ? path : "libopenal.so.1", RTLD_NOW | RTLD_LOCAL);
    if (!library) {
        fprintf(stderr, "[t2_openal] Cannot load OpenAL Soft (%s): %s\n",
                path ? path : "libopenal.so.1", dlerror());
        fprintf(stderr, "[t2_openal] Install the 32-bit package (Arch: lib32-openal, "
                        "Debian/Ubuntu: libopenal1:i386, Fedora: openal-soft.i686). The game runs without sound.\n");
        return;
    }
    int missing = 0;
#define RESOLVE(ret, name, args) \
    soft.name = (ret (*) args)dlsym(library, #name); \
    if (!soft.name) { fprintf(stderr, "[t2_openal] OpenAL Soft lacks %s\n", #name); missing = 1; }
    SOFT_FUNCTIONS(RESOLVE)
#undef RESOLVE
    soft_ready = !missing;
    TRACE("loaded %s\n", path ? path : "libopenal.so.1");
}

/* ── Devices and contexts ─────────────────────────────────────────────── */

static ALCdevice *output_device;
static int music_rate = 22050;  /* the Loki sampling-rate the game asked for */

EXPORT ALCdevice *alcOpenDevice(const ALCchar *spec) {
    if (!soft_ready) return NULL;
    if (spec) {
        const char *rate = strstr(spec, "sampling-rate");
        if (rate) {
            int value = atoi(rate + strlen("sampling-rate"));
            if (value >= 8000 && value <= 192000) music_rate = value;
        }
    }
    const char *name = env_text("T2LAUNCH_OPENAL_DEVICE");
    ALCdevice *device = soft.alcOpenDevice(name);
    if (!device && name) device = soft.alcOpenDevice(NULL);
    if (device) output_device = device;
    TRACE("alcOpenDevice(\"%s\") -> %s (%s), music at %d Hz\n", spec ? spec : "", device ? "ok" : "failed",
          device ? soft.alcGetString(device, 0x1005 /* ALC_DEVICE_SPECIFIER */) : "-", music_rate);
    return device;
}

EXPORT void alcCloseDevice(ALCdevice *device) {
    if (!soft_ready || !device) return;
    if (device == output_device) output_device = NULL;
    soft.alcCloseDevice(device);
}

EXPORT ALCcontext *alcCreateContext(ALCdevice *device, const ALint *attributes) {
    if (!soft_ready) return NULL;
    /* Loki's frequency and refresh are not OpenAL Soft's; let the device pick. */
    (void)attributes;
    ALCint list[3] = {0, 0, 0};
    const char *frequency = env_text("T2LAUNCH_OPENAL_FREQUENCY");
    if (frequency && atoi(frequency) > 0) { list[0] = ALC_FREQUENCY; list[1] = atoi(frequency); }
    ALCcontext *context = soft.alcCreateContext(device, list);
    TRACE("alcCreateContext -> %p\n", (void *)context);
    return context;
}

EXPORT ALCenum alcMakeContextCurrent(ALCcontext *context) {
    return soft_ready ? (ALCenum)soft.alcMakeContextCurrent(context) : 0;
}

static void streams_forget_all(void);

EXPORT void *alcUpdateContext(ALCcontext *context) {
    if (soft_ready && context) soft.alcProcessContext(context);
    return context;
}

EXPORT ALCenum alcDestroyContext(ALCcontext *context) {
    if (!soft_ready || !context) return 0;
    if (soft.alcGetCurrentContext() == context) {
        streams_forget_all();
        soft.alcMakeContextCurrent(NULL);
    }
    soft.alcDestroyContext(context);
    return 0;
}

EXPORT ALCcontext *alcGetCurrentContext(void) {
    return soft_ready ? soft.alcGetCurrentContext() : NULL;
}

static ALCdevice *current_device(void) {
    ALCcontext *context = soft.alcGetCurrentContext();
    return context ? soft.alcGetContextsDevice(context) : output_device;
}

EXPORT ALCenum alcGetError(void) {
    return soft_ready ? soft.alcGetError(current_device()) : 0;
}

EXPORT const ALCchar *alcGetErrorString(ALCenum error) {
    const ALCchar *text = soft_ready ? soft.alcGetString(current_device(), error) : NULL;
    return text ? text : "";
}

/* ── State ────────────────────────────────────────────────────────────── */

EXPORT void alEnable(ALenum c) { if (soft_ready) soft.alEnable(c); }
EXPORT void alDisable(ALenum c) { if (soft_ready) soft.alDisable(c); }
EXPORT ALboolean alIsEnabled(ALenum c) { return soft_ready ? soft.alIsEnabled(c) : AL_FALSE; }
EXPORT void alHint(ALenum target, ALenum mode) { (void)target; (void)mode; }
EXPORT ALboolean alGetBoolean(ALenum p) { return soft_ready ? soft.alGetBoolean(p) : AL_FALSE; }
EXPORT ALint alGetInteger(ALenum p) { return soft_ready ? soft.alGetInteger(p) : 0; }
EXPORT ALfloat alGetFloat(ALenum p) { return soft_ready ? soft.alGetFloat(p) : 0.0f; }
EXPORT ALdouble alGetDouble(ALenum p) { return soft_ready ? soft.alGetDouble(p) : 0.0; }
EXPORT void alGetBooleanv(ALenum p, ALboolean *v) { if (soft_ready) soft.alGetBooleanv(p, v); }
EXPORT void alGetIntegerv(ALenum p, ALint *v) { if (soft_ready) soft.alGetIntegerv(p, v); }
EXPORT void alGetFloatv(ALenum p, ALfloat *v) { if (soft_ready) soft.alGetFloatv(p, v); }
EXPORT void alGetDoublev(ALenum p, ALdouble *v) { if (soft_ready) soft.alGetDoublev(p, v); }

EXPORT const ALchar *alGetString(ALenum p) {
    const ALchar *text = soft_ready ? soft.alGetString(p) : NULL;
    return text ? text : "";
}

EXPORT ALenum alGetError(void) { return soft_ready ? soft.alGetError() : AL_NO_ERROR; }
EXPORT ALboolean alIsExtensionPresent(const ALchar *n) { return soft_ready && n ? soft.alIsExtensionPresent(n) : AL_FALSE; }

EXPORT ALenum alGetEnumValue(const ALchar *name) {
    if (!name) return 0;
    if (strcmp(name, "AL_GAIN_LINEAR_LOKI") == 0 || strcmp(name, "AL_GAIN_LINEAR") == 0) return LOKI_AL_GAIN_LINEAR;
    if (strcmp(name, "AL_STREAMING") == 0) return LOKI_AL_STREAMING;
    return soft_ready ? soft.alGetEnumValue(name) : 0;
}

EXPORT void alDistanceModel(ALenum model) { if (soft_ready) soft.alDistanceModel(model); }

/* ── Listener ─────────────────────────────────────────────────────────── */

static ALenum map_param(ALenum param) { return param == LOKI_AL_GAIN_LINEAR ? AL_GAIN : param; }

EXPORT void alListenerf(ALenum p, ALfloat v) { if (soft_ready) soft.alListenerf(map_param(p), v); }
EXPORT void alListener3f(ALenum p, ALfloat a, ALfloat b, ALfloat c) { if (soft_ready) soft.alListener3f(p, a, b, c); }
EXPORT void alListenerfv(ALenum p, const ALfloat *v) { if (soft_ready) soft.alListenerfv(map_param(p), v); }
EXPORT void alGetListenerf(ALenum p, ALfloat *v) { if (soft_ready) soft.alGetListenerf(map_param(p), v); }
EXPORT void alGetListenerfv(ALenum p, ALfloat *v) { if (soft_ready) soft.alGetListenerfv(map_param(p), v); }
EXPORT void alGetListeneri(ALenum p, ALint *v) { if (soft_ready) soft.alGetListeneri(p, v); }
EXPORT void alGetListeneriv(ALenum p, ALint *v) { if (soft_ready) soft.alGetListeneriv(p, v); }

/* ── Callback buffers and streamed sources ────────────────────────────── */

/* Loki's callback: fill up to `samples` 16-bit values at `outdata` and return
   how many were written; fewer means the stream ended (Tribes 2's MP3
   callback then rewinds itself). */
typedef ALint (*loki_callback_t)(ALuint sid, ALuint bid, ALshort *outdata, ALenum format, ALint freq, ALint samples);

#define CALLBACK_BUFFERS 32
#define STREAMS 32
#define STREAM_QUEUE 4
#define STREAM_CHUNK_FRAMES 2048

static struct callback_buffer {
    ALuint id;
    loki_callback_t callback;
    int channels, rate;
} callback_buffers[CALLBACK_BUFFERS];

/* Per-buffer channel/rate set with alBufferi_LOKI before the callback is set. */
static struct { ALuint id; int channels, rate; } buffer_params[CALLBACK_BUFFERS];

static struct stream {
    ALuint source;
    struct callback_buffer *buffer;  /* NULL when the slot is free */
    ALuint queue[STREAM_QUEUE];
    int queued;    /* real buffers created */
    int playing;   /* the game started it and has not stopped it */
    int paused;
    int looping;
    int ended;     /* non-looping stream returned short; drain then stop */
} streams[STREAMS];

/* Loki per-source flags that OpenAL Soft does not have. */
#define FLAG_SLOTS 256
static struct { ALuint source; ALint streaming; } source_flags[FLAG_SLOTS];

static pthread_mutex_t stream_lock = PTHREAD_MUTEX_INITIALIZER;
static pthread_t stream_thread;
static int stream_thread_started;

static struct callback_buffer *find_callback_buffer(ALuint id) {
    if (!id) return NULL;
    for (int i = 0; i < CALLBACK_BUFFERS; i++)
        if (callback_buffers[i].callback && callback_buffers[i].id == id) return &callback_buffers[i];
    return NULL;
}

static struct stream *find_stream(ALuint source) {
    for (int i = 0; i < STREAMS; i++)
        if (streams[i].buffer && streams[i].source == source) return &streams[i];
    return NULL;
}

/* Fill one real buffer from the game's callback. Returns 0 when nothing was
   produced. Call with stream_lock held. */
static int fill_chunk(struct stream *s, ALuint real) {
    static ALshort chunk[STREAM_CHUNK_FRAMES * 2];
    struct callback_buffer *b = s->buffer;
    int channels = b->channels == 2 ? 2 : 1;
    ALint wanted = STREAM_CHUNK_FRAMES * channels, got = 0;
    ALenum format = channels == 2 ? AL_FORMAT_STEREO16 : AL_FORMAT_MONO16;
    while (got < wanted) {
        ALint n = b->callback(s->source, b->id, chunk + got, format, b->rate, wanted - got);
        if (n < 0) n = 0;
        if (n > wanted - got) n = wanted - got;
        got += n;
        if (got < wanted) {  /* short read: the track ended (the callback rewinds) */
            if (!s->looping) { s->ended = 1; break; }
            if (n == 0) break;  /* produced nothing; try again next tick */
        }
    }
    got -= got % channels;
    if (got <= 0) return 0;
    soft.alBufferData(real, format, chunk, got * (ALsizei)sizeof(ALshort), b->rate);
    return 1;
}

/* Start feeding a source. Call with stream_lock held. */
static void stream_start(struct stream *s) {
    soft.alSourceStop(s->source);
    soft.alSourcei(s->source, AL_BUFFER, 0);
    soft.alSourcei(s->source, AL_LOOPING, AL_FALSE);
    if (!s->queued) {
        soft.alGenBuffers(STREAM_QUEUE, s->queue);
        ALenum error = soft.alGetError();
        if (error != AL_NO_ERROR) { TRACE("stream on source %u: no buffers (0x%x)\n", s->source, error); return; }
        s->queued = STREAM_QUEUE;
    }
    s->ended = 0;
    int filled = 0;
    for (int i = 0; i < STREAM_QUEUE && !s->ended; i++) {
        if (!fill_chunk(s, s->queue[i])) break;
        soft.alSourceQueueBuffers(s->source, 1, &s->queue[i]);
        filled++;
    }
    s->playing = filled > 0;
    s->paused = 0;
    if (filled) soft.alSourcePlay(s->source);
    TRACE("stream on source %u: started (%d Hz, %d ch, %d chunks)\n", s->source, s->buffer->rate,
          s->buffer->channels, filled);
}

/* Stop a source and drop its queue. Call with stream_lock held. */
static void stream_stop(struct stream *s) {
    soft.alSourceStop(s->source);
    soft.alSourcei(s->source, AL_BUFFER, 0);
    s->playing = s->paused = s->ended = 0;
}

static void stream_release(struct stream *s) {
    stream_stop(s);
    if (s->queued) soft.alDeleteBuffers(s->queued, s->queue);
    memset(s, 0, sizeof(*s));
}

static void streams_forget_all(void) {
    pthread_mutex_lock(&stream_lock);
    for (int i = 0; i < STREAMS; i++)
        if (streams[i].buffer) stream_release(&streams[i]);
    pthread_mutex_unlock(&stream_lock);
}

static void *stream_main(void *arg) {
    (void)arg;
    for (;;) {
        struct timespec pause = {0, 20 * 1000 * 1000};
        nanosleep(&pause, NULL);
        pthread_mutex_lock(&stream_lock);
        if (soft.alcGetCurrentContext()) {
            for (int i = 0; i < STREAMS; i++) {
                struct stream *s = &streams[i];
                if (!s->buffer || !s->playing || s->paused) continue;
                ALint processed = 0, queued = 0, state = 0;
                soft.alGetSourcei(s->source, AL_BUFFERS_PROCESSED, &processed);
                while (processed-- > 0) {
                    ALuint real = 0;
                    soft.alSourceUnqueueBuffers(s->source, 1, &real);
                    if (!s->ended && fill_chunk(s, real))
                        soft.alSourceQueueBuffers(s->source, 1, &real);
                }
                soft.alGetSourcei(s->source, AL_BUFFERS_QUEUED, &queued);
                soft.alGetSourcei(s->source, AL_SOURCE_STATE, &state);
                if (queued == 0) {
                    s->playing = 0;  /* drained: the track is over */
                    TRACE("stream on source %u: ended\n", s->source);
                } else if (state != AL_PLAYING) {
                    soft.alSourcePlay(s->source);  /* recover from an underrun */
                }
            }
        }
        pthread_mutex_unlock(&stream_lock);
    }
    return NULL;
}

static void ensure_stream_thread(void) {
    if (stream_thread_started) return;
    pthread_attr_t attr;
    pthread_attr_init(&attr);
    pthread_attr_setdetachstate(&attr, PTHREAD_CREATE_DETACHED);
    if (pthread_create(&stream_thread, &attr, stream_main, NULL) == 0) stream_thread_started = 1;
    pthread_attr_destroy(&attr);
}

EXPORT void alBufferDataWithCallback_LOKI(ALuint bid, loki_callback_t callback) {
    if (!soft_ready || !bid) return;
    pthread_mutex_lock(&stream_lock);
    struct callback_buffer *b = find_callback_buffer(bid);
    if (!b)
        for (int i = 0; i < CALLBACK_BUFFERS && !b; i++)
            if (!callback_buffers[i].callback) b = &callback_buffers[i];
    if (b) {
        b->id = bid;
        b->callback = callback;
        b->channels = 1;
        b->rate = music_rate;
        for (int i = 0; i < CALLBACK_BUFFERS; i++)
            if (buffer_params[i].id == bid) {
                if (buffer_params[i].channels) b->channels = buffer_params[i].channels;
                if (buffer_params[i].rate) b->rate = buffer_params[i].rate;
            }
        if (!callback) memset(b, 0, sizeof(*b));
    }
    pthread_mutex_unlock(&stream_lock);
    if (callback) ensure_stream_thread();
    TRACE("buffer %u: callback %p\n", bid, (void *)callback);
}

EXPORT void alBufferi_LOKI(ALuint bid, ALenum param, ALint value) {
    if (param != AL_CHANNELS && param != AL_FREQUENCY) return;
    pthread_mutex_lock(&stream_lock);
    int slot = -1;
    for (int i = 0; i < CALLBACK_BUFFERS; i++)
        if (buffer_params[i].id == bid) { slot = i; break; }
    for (int i = 0; i < CALLBACK_BUFFERS && slot < 0; i++)
        if (!buffer_params[i].id) slot = i;
    if (slot >= 0) {
        buffer_params[slot].id = bid;
        if (param == AL_CHANNELS) buffer_params[slot].channels = value;
        else buffer_params[slot].rate = value;
    }
    struct callback_buffer *b = find_callback_buffer(bid);
    if (b && param == AL_CHANNELS && (value == 1 || value == 2)) b->channels = value;
    if (b && param == AL_FREQUENCY && value >= 4000) b->rate = value;
    pthread_mutex_unlock(&stream_lock);
}

/* ── Sources ──────────────────────────────────────────────────────────── */

static void set_streaming_flag(ALuint source, ALint value) {
    int free_slot = -1;
    for (int i = 0; i < FLAG_SLOTS; i++) {
        if (source_flags[i].source == source) { source_flags[i].streaming = value; return; }
        if (!source_flags[i].source && free_slot < 0) free_slot = i;
    }
    if (free_slot >= 0) { source_flags[free_slot].source = source; source_flags[free_slot].streaming = value; }
}

static ALint get_streaming_flag(ALuint source) {
    for (int i = 0; i < FLAG_SLOTS; i++)
        if (source_flags[i].source == source) return source_flags[i].streaming;
    return 0;
}

EXPORT void alGenSources(ALsizei n, ALuint *ids) { if (soft_ready) soft.alGenSources(n, ids); }

EXPORT void alDeleteSources(ALsizei n, const ALuint *ids) {
    if (!soft_ready) return;
    pthread_mutex_lock(&stream_lock);
    for (ALsizei i = 0; i < n; i++) {
        struct stream *s = find_stream(ids[i]);
        if (s) stream_release(s);
        for (int j = 0; j < FLAG_SLOTS; j++)
            if (source_flags[j].source == ids[i]) source_flags[j].source = 0;
    }
    soft.alDeleteSources(n, ids);
    pthread_mutex_unlock(&stream_lock);
}

EXPORT ALboolean alIsSource(ALuint id) { return soft_ready ? soft.alIsSource(id) : AL_FALSE; }

EXPORT void alSourcei(ALuint source, ALenum param, ALint value) {
    if (!soft_ready) return;
    if (param == LOKI_AL_STREAMING) { pthread_mutex_lock(&stream_lock); set_streaming_flag(source, value); pthread_mutex_unlock(&stream_lock); return; }
    if (param == LOKI_AL_GAIN_LINEAR) { soft.alSourcef(source, AL_GAIN, (ALfloat)value); return; }
    if (param == AL_BUFFER || param == AL_LOOPING) {
        pthread_mutex_lock(&stream_lock);
        struct stream *s = find_stream(source);
        if (param == AL_LOOPING && s) {
            s->looping = value != 0;
            pthread_mutex_unlock(&stream_lock);
            return;  /* the queue itself must not loop */
        }
        if (param == AL_BUFFER) {
            struct callback_buffer *b = find_callback_buffer((ALuint)value);
            if (b) {
                ALint looping = 0;
                soft.alGetSourcei(source, AL_LOOPING, &looping);
                if (!s)
                    for (int i = 0; i < STREAMS && !s; i++)
                        if (!streams[i].buffer) { s = &streams[i]; memset(s, 0, sizeof(*s)); }
                if (s) {
                    s->source = source;
                    stream_stop(s);
                    s->buffer = b;
                    s->looping = looping != 0;
                    pthread_mutex_unlock(&stream_lock);
                    return;
                }
            } else if (s) {
                ALint looping = s->looping;
                stream_release(s);
                soft.alSourcei(source, AL_LOOPING, looping);
            }
        }
        pthread_mutex_unlock(&stream_lock);
    }
    soft.alSourcei(source, param, value);
}

EXPORT void alSourcef(ALuint source, ALenum param, ALfloat value) {
    if (!soft_ready) return;
    if (param == LOKI_AL_STREAMING) return;
    soft.alSourcef(source, map_param(param), value);
}

EXPORT void alSource3f(ALuint s, ALenum p, ALfloat a, ALfloat b, ALfloat c) { if (soft_ready) soft.alSource3f(s, p, a, b, c); }

EXPORT void alSourcefv(ALuint source, ALenum param, const ALfloat *values) {
    if (!soft_ready || !values) return;
    if (param == LOKI_AL_GAIN_LINEAR) { soft.alSourcef(source, AL_GAIN, values[0]); return; }
    soft.alSourcefv(source, param, values);
}

EXPORT void alGetSourcef(ALuint source, ALenum param, ALfloat *value) {
    if (soft_ready && value) soft.alGetSourcef(source, map_param(param), value);
}

EXPORT void alGetSourcefv(ALuint source, ALenum param, ALfloat *values) {
    if (!soft_ready || !values) return;
    if (param == LOKI_AL_GAIN_LINEAR) { soft.alGetSourcef(source, AL_GAIN, values); return; }
    soft.alGetSourcefv(source, param, values);
}

static void get_source_int(ALuint source, ALenum param, ALint *value) {
    if (!soft_ready || !value) return;
    if (param == LOKI_AL_STREAMING) {
        pthread_mutex_lock(&stream_lock);
        *value = get_streaming_flag(source);
        pthread_mutex_unlock(&stream_lock);
        return;
    }
    pthread_mutex_lock(&stream_lock);
    struct stream *s = find_stream(source);
    if (s && param == AL_BUFFER) { *value = (ALint)s->buffer->id; pthread_mutex_unlock(&stream_lock); return; }
    if (s && param == AL_LOOPING) { *value = s->looping; pthread_mutex_unlock(&stream_lock); return; }
    if (s && param == AL_SOURCE_STATE) {
        *value = s->paused ? AL_PAUSED : s->playing ? AL_PLAYING : AL_STOPPED;
        pthread_mutex_unlock(&stream_lock);
        return;
    }
    pthread_mutex_unlock(&stream_lock);
    soft.alGetSourcei(source, param, value);
}

EXPORT void alGetSourcei(ALuint source, ALenum param, ALint *value) { get_source_int(source, param, value); }
EXPORT void alGetSourceiv(ALuint source, ALenum param, ALint *value) { get_source_int(source, param, value); }

EXPORT void alSourcePlay(ALuint source) {
    if (!soft_ready) return;
    pthread_mutex_lock(&stream_lock);
    struct stream *s = find_stream(source);
    if (s) {
        if (s->paused) { s->paused = 0; soft.alSourcePlay(source); }
        else stream_start(s);
        pthread_mutex_unlock(&stream_lock);
        return;
    }
    pthread_mutex_unlock(&stream_lock);
    soft.alSourcePlay(source);
}

EXPORT void alSourceStop(ALuint source) {
    if (!soft_ready) return;
    pthread_mutex_lock(&stream_lock);
    struct stream *s = find_stream(source);
    if (s) stream_stop(s);
    else soft.alSourceStop(source);
    pthread_mutex_unlock(&stream_lock);
}

EXPORT void alSourcePause(ALuint source) {
    if (!soft_ready) return;
    pthread_mutex_lock(&stream_lock);
    struct stream *s = find_stream(source);
    if (s && s->playing) s->paused = 1;
    soft.alSourcePause(source);
    pthread_mutex_unlock(&stream_lock);
}

EXPORT void alSourceRewind(ALuint source) { alSourceStop(source); }

EXPORT void alSourcePlayv(ALsizei n, const ALuint *ids) { for (ALsizei i = 0; i < n; i++) alSourcePlay(ids[i]); }
EXPORT void alSourceStopv(ALsizei n, const ALuint *ids) { for (ALsizei i = 0; i < n; i++) alSourceStop(ids[i]); }
EXPORT void alSourcePausev(ALsizei n, const ALuint *ids) { for (ALsizei i = 0; i < n; i++) alSourcePause(ids[i]); }

/* ── Buffers ──────────────────────────────────────────────────────────── */

EXPORT void alGenBuffers(ALsizei n, ALuint *ids) { if (soft_ready) soft.alGenBuffers(n, ids); }

EXPORT void alDeleteBuffers(ALsizei n, const ALuint *ids) {
    if (!soft_ready) return;
    pthread_mutex_lock(&stream_lock);
    for (ALsizei i = 0; i < n; i++) {
        struct callback_buffer *b = find_callback_buffer(ids[i]);
        if (b) {
            for (int j = 0; j < STREAMS; j++)
                if (streams[j].buffer == b) stream_release(&streams[j]);
            memset(b, 0, sizeof(*b));
        }
        for (int j = 0; j < CALLBACK_BUFFERS; j++)
            if (buffer_params[j].id == ids[i]) memset(&buffer_params[j], 0, sizeof(buffer_params[j]));
    }
    soft.alDeleteBuffers(n, ids);
    pthread_mutex_unlock(&stream_lock);
}

EXPORT ALboolean alIsBuffer(ALuint id) { return soft_ready ? soft.alIsBuffer(id) : AL_FALSE; }

EXPORT void alBufferData(ALuint id, ALenum format, const ALvoid *data, ALsizei size, ALsizei freq) {
    if (soft_ready) soft.alBufferData(id, format, data, size, freq);
}

/* Loki's append for streaming buffers; Tribes 2 binds it but never calls it. */
EXPORT ALsizei alBufferAppendData(ALuint id, ALenum format, const ALvoid *data, ALsizei size, ALsizei freq) {
    alBufferData(id, format, data, size, freq);
    return size;
}

EXPORT void alGetBufferf(ALuint id, ALenum p, ALfloat *v) { if (soft_ready && v) soft.alGetBufferf(id, p, v); }

EXPORT void alGetBufferi(ALuint id, ALenum param, ALint *value) {
    if (!soft_ready || !value) return;
    pthread_mutex_lock(&stream_lock);
    struct callback_buffer *b = find_callback_buffer(id);
    if (b && (param == AL_CHANNELS || param == AL_FREQUENCY || param == AL_BITS)) {
        *value = param == AL_CHANNELS ? b->channels : param == AL_FREQUENCY ? b->rate : 16;
        pthread_mutex_unlock(&stream_lock);
        return;
    }
    pthread_mutex_unlock(&stream_lock);
    soft.alGetBufferi(id, param, value);
}

/* ── Voice capture (Loki AL_EXT_capture) ──────────────────────────────── */

static ALCdevice *capture_device;
static ALenum capture_format;
static ALuint capture_rate;
static ALCsizei capture_frames;
static int capture_running;
static pthread_mutex_t capture_lock = PTHREAD_MUTEX_INITIALIZER;
static float mic_gain = 1.0f, mic_gate = 0.0f;

/* t2_oss.so's noise gate: a peak envelope follower with a hold time and
   smoothed gain changes, so speech is not clipped and the gate does not click. */
static struct { float envelope, level; int hold; } gate;

static void gate_apply(void *data, int count, int s16, float rate) {
    if (mic_gate <= 0.0f) return;
    int hold_samples = (int)(rate * 0.25f);           /* stay open 250 ms after speech */
    float decay = 1.0f - 1.0f / (rate * 0.02f);       /* envelope falls over ~20 ms */
    float up = 1.0f / (rate * 0.005f);                /* open in ~5 ms */
    float down = 1.0f / (rate * 0.04f);               /* close in ~40 ms */
    short *samples = data;
    unsigned char *bytes = data;
    for (int i = 0; i < count; i++) {
        float value = s16 ? samples[i] / 32768.0f : ((int)bytes[i] - 128) / 128.0f;
        float magnitude = value < 0.0f ? -value : value;
        gate.envelope = magnitude > gate.envelope ? magnitude : gate.envelope * decay;
        if (gate.envelope >= mic_gate) gate.hold = hold_samples;
        else if (gate.hold > 0) gate.hold--;
        float target = gate.hold > 0 ? 1.0f : 0.0f;
        if (gate.level < target) { gate.level += up; if (gate.level > target) gate.level = target; }
        else if (gate.level > target) { gate.level -= down; if (gate.level < target) gate.level = target; }
        value *= gate.level;
        if (s16) samples[i] = (short)(value * 32767.0f);
        else bytes[i] = (unsigned char)(value * 127.0f + 128.5f);
    }
}

static void read_mic_settings(void) {
    const char *gain = env_text("T2LAUNCH_MIC_GAIN");
    mic_gain = gain ? (float)atof(gain) : 1.0f;
    if (mic_gain < 0.0f) mic_gain = 0.0f;
    if (mic_gain > 8.0f) mic_gain = 8.0f;
    const char *threshold = env_text("T2LAUNCH_MIC_GATE");
    float percent = threshold ? (float)atof(threshold) : 0.0f;
    mic_gate = percent <= 0.0f ? 0.0f : (percent > 50.0f ? 50.0f : percent) / 100.0f;
}

static ALboolean alCaptureInit_EXT_locked(ALenum format, ALuint rate, ALsizei bytes) {
    if (!soft_ready) return AL_FALSE;
    if (capture_device) { soft.alcCaptureCloseDevice(capture_device); capture_device = NULL; }
    int frame = format == AL_FORMAT_STEREO16 ? 4 : format == AL_FORMAT_MONO8 ? 1 : format == AL_FORMAT_STEREO8 ? 2 : 2;
    /* Keep about a second so a slow frame does not drop speech. */
    ALCsizei frames = bytes / frame;
    if (frames < (ALCsizei)rate) frames = (ALCsizei)rate;
    read_mic_settings();
    memset(&gate, 0, sizeof(gate));
    capture_device = soft.alcCaptureOpenDevice(NULL, rate, format, frames);
    capture_format = format;
    capture_rate = rate;
    capture_frames = frames;
    capture_running = 0;
    TRACE("alCaptureInit_EXT(0x%x, %u Hz) -> %s\n", format, rate, capture_device ? "ok" : "failed");
    return capture_device ? AL_TRUE : AL_FALSE;
}

static ALboolean alCaptureDestroy_EXT_locked(void) {
    if (soft_ready && capture_device) soft.alcCaptureCloseDevice(capture_device);
    capture_device = NULL;
    capture_running = 0;
    return AL_TRUE;
}

static ALboolean alCaptureStart_EXT_locked(void) {
    if (!soft_ready || !capture_device) return AL_FALSE;
    soft.alcCaptureStart(capture_device);
    capture_running = 1;
    return AL_TRUE;
}

static ALboolean alCaptureStop_EXT_locked(void) {
    if (!soft_ready || !capture_device) return AL_FALSE;
    soft.alcCaptureStop(capture_device);
    capture_running = 0;
    return AL_TRUE;
}

/* Copies what has been recorded, up to `bytes`, and returns the byte count. */
static ALsizei alCaptureGetData_EXT_locked(ALvoid *data, ALsizei bytes, ALenum format, ALuint rate) {
    (void)format; (void)rate;
    if (!soft_ready || !capture_device || !data || bytes <= 0) return 0;
    int frame = capture_format == AL_FORMAT_STEREO16 ? 4 : capture_format == AL_FORMAT_MONO8 ? 1
              : capture_format == AL_FORMAT_STEREO8 ? 2 : 2;
    ALCint available = 0;
    soft.alcGetIntegerv(capture_device, ALC_CAPTURE_SAMPLES, 1, &available);
    ALCsizei frames = bytes / frame;
    if (available < frames) frames = available;
    if (frames <= 0) return 0;
    soft.alcCaptureSamples(capture_device, data, frames);
    if (mic_gain != 1.0f && (capture_format == AL_FORMAT_MONO16 || capture_format == AL_FORMAT_STEREO16)) {
        short *samples = data;
        for (ALCsizei i = 0; i < frames * (frame / 2); i++) {
            float v = samples[i] * mic_gain;
            samples[i] = (short)(v > 32767.0f ? 32767 : v < -32768.0f ? -32768 : v);
        }
    }
    int s16 = capture_format == AL_FORMAT_MONO16 || capture_format == AL_FORMAT_STEREO16;
    int channels = capture_format == AL_FORMAT_STEREO16 || capture_format == AL_FORMAT_STEREO8 ? 2 : 1;
    gate_apply(data, frames * channels, s16, (float)capture_rate * (float)channels);
    return frames * frame;
}

EXPORT ALboolean alCaptureInit_EXT(ALenum format, ALuint rate, ALsizei bytes) {
    pthread_mutex_lock(&capture_lock);
    ALboolean result = alCaptureInit_EXT_locked(format, rate, bytes);
    pthread_mutex_unlock(&capture_lock);
    return result;
}

EXPORT ALboolean alCaptureDestroy_EXT(void) {
    pthread_mutex_lock(&capture_lock);
    ALboolean result = alCaptureDestroy_EXT_locked();
    pthread_mutex_unlock(&capture_lock);
    return result;
}

EXPORT ALboolean alCaptureStart_EXT(void) {
    pthread_mutex_lock(&capture_lock);
    ALboolean result = alCaptureStart_EXT_locked();
    pthread_mutex_unlock(&capture_lock);
    return result;
}

EXPORT ALboolean alCaptureStop_EXT(void) {
    pthread_mutex_lock(&capture_lock);
    ALboolean result = alCaptureStop_EXT_locked();
    pthread_mutex_unlock(&capture_lock);
    return result;
}

EXPORT ALsizei alCaptureGetData_EXT(ALvoid *data, ALsizei bytes, ALenum format, ALuint rate) {
    pthread_mutex_lock(&capture_lock);
    ALsizei result = alCaptureGetData_EXT_locked(data, bytes, format, rate);
    pthread_mutex_unlock(&capture_lock);
    return result;
}

/* Called by t2_hook after the in-game Output or Microphone list changed
   T2LAUNCH_AUDIO_OUTPUT / _INPUT: move the output to the new device and
   reopen the microphone there. */
typedef ALCboolean (*reopen_device_t)(ALCdevice *, const ALCchar *, const ALCint *);

EXPORT void t2_openal_reopen(void) {
    if (!soft_ready) return;
    route_devices(1);
    if (output_device && soft.alcIsExtensionPresent(output_device, "ALC_SOFT_reopen_device")) {
        reopen_device_t reopen = (reopen_device_t)soft.alcGetProcAddress(output_device, "alcReopenDeviceSOFT");
        const char *name = env_text("T2LAUNCH_OPENAL_DEVICE");
        ALCint none[1] = {0};
        ALCboolean moved = reopen ? reopen(output_device, name, none) : 0;
        TRACE("output reopened: %s\n", moved ? "ok" : "failed");
    } else if (output_device) {
        fprintf(stderr, "[t2_openal] This OpenAL Soft cannot switch output devices while running (needs 1.23); "
                        "the new output applies after a restart.\n");
    }
    pthread_mutex_lock(&capture_lock);
    if (capture_device) {
        soft.alcCaptureCloseDevice(capture_device);
        read_mic_settings();
        capture_device = soft.alcCaptureOpenDevice(NULL, capture_rate, capture_format, capture_frames);
        if (capture_device && capture_running) soft.alcCaptureStart(capture_device);
        TRACE("microphone reopened: %s\n", capture_device ? "ok" : "failed");
    }
    pthread_mutex_unlock(&capture_lock);
}

/* ── ALUT (bound by the client, never called) ─────────────────────────── */

EXPORT void alutInit(int *argc, char **argv) { (void)argc; (void)argv; }
EXPORT void alutExit(void) {}
EXPORT ALboolean alutLoadWAV(const char *name, ALvoid **wave, ALsizei *format, ALsizei *size,
                             ALsizei *bits, ALsizei *freq) {
    (void)name; (void)format; (void)size; (void)bits; (void)freq;
    if (wave) *wave = NULL;
    return AL_FALSE;
}

/* ── Extension lookup ─────────────────────────────────────────────────── */

EXPORT void *alGetProcAddress(const ALchar *name) {
    static const struct { const char *name; void *function; } loki[] = {
        {"alBufferDataWithCallback_LOKI", (void *)alBufferDataWithCallback_LOKI},
        {"alBufferi_LOKI", (void *)alBufferi_LOKI},
        {"alBufferAppendData_LOKI", (void *)alBufferAppendData},
        {"alCaptureInit_EXT", (void *)alCaptureInit_EXT},
        {"alCaptureDestroy_EXT", (void *)alCaptureDestroy_EXT},
        {"alCaptureStart_EXT", (void *)alCaptureStart_EXT},
        {"alCaptureStop_EXT", (void *)alCaptureStop_EXT},
        {"alCaptureGetData_EXT", (void *)alCaptureGetData_EXT},
    };
    if (!name) return NULL;
    for (size_t i = 0; i < sizeof(loki) / sizeof(loki[0]); i++)
        if (strcmp(name, loki[i].name) == 0) return loki[i].function;
    /* Return this file's wrapper for core names so enum mapping still applies. */
    Dl_info self;
    if (dladdr((void *)alGetProcAddress, &self) && self.dli_fname) {
        void *handle = dlopen(self.dli_fname, RTLD_NOW | RTLD_NOLOAD);
        if (handle) {
            void *function = dlsym(handle, (const char *)name);
            dlclose(handle);
            if (function) return function;
        }
    }
    return soft_ready ? soft.alGetProcAddress(name) : NULL;
}
