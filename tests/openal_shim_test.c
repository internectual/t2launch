/* Exercises t2_openal.so the way Tribes 2 does: binds every name the client's
   lokiOpenAL.cc looks up, opens the device with a Loki configuration string,
   sets gains with AL_GAIN_LINEAR_LOKI, and streams music through
   alBufferDataWithCallback_LOKI. Needs 32-bit OpenAL Soft; runs on its null
   output, so nothing is heard.

     gcc -m32 -std=gnu99 -o /tmp/openal_shim_test tests/openal_shim_test.c -ldl
     ALSOFT_DRIVERS=null /tmp/openal_shim_test games/tribes2/t2_openal.so */
#define _GNU_SOURCE
#include <dlfcn.h>
#include <math.h>
#include <stdio.h>
#include <string.h>
#include <time.h>

#define CHECK(c) do { if (!(c)) { printf("FAIL %s:%d %s\n", __FILE__, __LINE__, #c); return 1; } } while (0)

/* Every name the client passes to dlsym (tribes2.dynamic 0x081D6F2C), after
   its own renames (alGetSourcei -> alGetSourceiv and so on). The AL_EXT_IASIG
   group is never bound because the client's alGetString wrapper reports only
   AL_EXT_DYNAMIX. */
static const char *client_names[] = {
    "alcOpenDevice", "alcCloseDevice", "alDistanceModel", "alcCreateContext", "alEnable", "alDisable",
    "alIsEnabled", "alHint", "alGetBoolean", "alGetInteger", "alGetFloat", "alGetDouble", "alGetBooleanv",
    "alGetIntegerv", "alGetFloatv", "alGetDoublev", "alGetString", "alGetError", "alIsExtensionPresent",
    "alGetProcAddress", "alGetEnumValue", "alListenerf", "alListener3f", "alListenerfv", "alGetListeneriv",
    "alGetListenerfv", "alGenSources", "alDeleteSources", "alIsSource", "alSourcei", "alSourcef",
    "alSource3f", "alSourcefv", "alGetSourceiv", "alGetSourcefv", "alSourcePlayv", "alSourceStopv",
    "alSourcePlay", "alSourcePause", "alSourceStop", "alGenBuffers", "alDeleteBuffers", "alIsBuffer",
    "alBufferData", "alBufferAppendData", "alGetBufferi", "alGetBufferf", "alcMakeContextCurrent",
    "alcUpdateContext", "alcDestroyContext", "alcGetError", "alcGetErrorString", "alcGetCurrentContext",
    "alutInit", "alutExit", "alutLoadWAV",
    /* AL_EXT_DYNAMIX group that Loki provided */
    "alBufferi_LOKI", "alCaptureInit_EXT", "alCaptureDestroy_EXT", "alCaptureStart_EXT", "alCaptureStop_EXT",
    "alCaptureGetData_EXT",
};

typedef int (*callback_t)(unsigned, unsigned, short *, int, int, int);
static int callback_calls, callback_values, track_values = -1, track_pos;

static int music(unsigned sid, unsigned bid, short *out, int format, int freq, int samples) {
    (void)sid; (void)bid; (void)format; (void)freq;
    callback_calls++;
    int n = samples;
    if (track_values >= 0 && track_pos + n > track_values) n = track_values - track_pos;
    for (int i = 0; i < n; i++) out[i] = (short)(3000 * sin((track_pos + i) * 0.06));
    track_pos += n;
    callback_values += n;
    return n;
}

static void sleep_ms(int ms) { struct timespec t = {ms / 1000, (ms % 1000) * 1000000L}; nanosleep(&t, NULL); }

int main(int argc, char **argv) {
    CHECK(argc > 1);
    void *al = dlopen(argv[1], RTLD_NOW | RTLD_LOCAL);
    if (!al) { printf("FAIL dlopen: %s\n", dlerror()); return 1; }
    for (size_t i = 0; i < sizeof(client_names) / sizeof(client_names[0]); i++)
        if (!dlsym(al, client_names[i])) { printf("FAIL missing %s\n", client_names[i]); return 1; }

#define BIND(type, name) __typeof__(type) name = (__typeof__(type))dlsym(al, #name)
    BIND(void *(*)(const char *), alcOpenDevice);
    BIND(void *(*)(void *, const int *), alcCreateContext);
    BIND(int (*)(void *), alcMakeContextCurrent);
    BIND(int (*)(void *), alcDestroyContext);
    BIND(void (*)(void *), alcCloseDevice);
    BIND(void *(*)(const char *), alGetProcAddress);
    BIND(void (*)(int), alDistanceModel);
    BIND(int (*)(void), alGetError);
    BIND(void (*)(int, unsigned *), alGenSources);
    BIND(void (*)(int, unsigned *), alGenBuffers);
    BIND(void (*)(unsigned, int, int), alSourcei);
    BIND(void (*)(unsigned, int, float), alSourcef);
    BIND(void (*)(unsigned, int, float *), alGetSourcefv);
    BIND(void (*)(unsigned, int, int *), alGetSourceiv);
    BIND(void (*)(int, float), alListenerf);
    BIND(void (*)(int, float *), alGetListenerfv);
    BIND(void (*)(unsigned), alSourcePlay);
    BIND(void (*)(unsigned), alSourceStop);
    BIND(void (*)(int, unsigned *), alDeleteSources);
    BIND(void (*)(int, unsigned *), alDeleteBuffers);
    BIND(char (*)(int, unsigned, int), alCaptureInit_EXT);
    BIND(int (*)(void *, int, int, unsigned), alCaptureGetData_EXT);

    /* The client's device and context setup (0x081D6C08). */
    void *device = alcOpenDevice("'( (sampling-rate 22050 ))");
    CHECK(device);
    int loki_attributes[] = {0x100, 22050, 0x101, 15, 0};
    void *context = alcCreateContext(device, loki_attributes);
    CHECK(context);
    alcMakeContextCurrent(context);
    alDistanceModel(0xD002);
    CHECK(alGetError() == 0);

    /* Linear gains on relative sources and the listener. */
    unsigned sources[2];
    alGenSources(2, sources);
    alSourcei(sources[0], 0x202 /* AL_SOURCE_RELATIVE */, 1);
    alSourcef(sources[0], 0x20000, 0.25f);
    float gain = 0;
    alGetSourcefv(sources[0], 0x100A, &gain);
    CHECK(fabsf(gain - 0.25f) < 1e-4f);
    alListenerf(0x20000, 0.5f);
    alGetListenerfv(0x100A, &gain);
    CHECK(fabsf(gain - 0.5f) < 1e-4f);
    alSourcei(sources[0], 0x1008 /* AL_STREAMING */, 1);
    int streaming = 0;
    alGetSourceiv(sources[0], 0x1008, &streaming);
    CHECK(streaming == 1);
    CHECK(alGetError() == 0);

    /* Music the way 0x081D6AE8 sets it up: channels, then the callback. */
    void (*buffer_i)(unsigned, int, int) = (void (*)(unsigned, int, int))alGetProcAddress("alBufferi_LOKI");
    void (*with_callback)(unsigned, callback_t) =
        (void (*)(unsigned, callback_t))alGetProcAddress("alBufferDataWithCallback_LOKI");
    CHECK(buffer_i && with_callback);
    CHECK(alGetProcAddress("alSourcef") == (void *)alSourcef);
    unsigned buffer;
    alGenBuffers(1, &buffer);
    buffer_i(buffer, 0x2003 /* AL_CHANNELS */, 2);
    with_callback(buffer, music);
    alSourcei(sources[1], 0x202, 1);
    alSourcei(sources[1], 0x1007 /* AL_LOOPING */, 1);
    alSourcei(sources[1], 0x1009 /* AL_BUFFER */, (int)buffer);
    int value = 0;
    alGetSourceiv(sources[1], 0x1009, &value);
    CHECK(value == (int)buffer);
    alSourcePlay(sources[1]);
    sleep_ms(600);
    alGetSourceiv(sources[1], 0x1010, &value);
    CHECK(value == 0x1012 /* AL_PLAYING */);
    /* 0.6 s of 22050 Hz stereo is ~26k values; the queue runs ahead a little. */
    CHECK(callback_values > 20000);
    /* The in-game device lists switch the output while music plays. */
    void (*reopen)(void) = (void (*)(void))dlsym(al, "t2_openal_reopen");
    CHECK(reopen);
    int before = callback_values;
    reopen();
    sleep_ms(400);
    alGetSourceiv(sources[1], 0x1010, &value);
    CHECK(value == 0x1012);
    CHECK(callback_values > before + 10000);
    int calls = callback_calls;
    alSourceStop(sources[1]);
    alGetSourceiv(sources[1], 0x1010, &value);
    CHECK(value == 0x1014 /* AL_STOPPED */);
    sleep_ms(100);
    CHECK(callback_calls == calls);

    /* A non-looping track that ends stops its source. */
    track_values = 22050;  /* half a second of stereo */
    track_pos = 0;
    alSourcei(sources[1], 0x1007, 0);
    alSourcePlay(sources[1]);
    value = 0;
    for (int i = 0; i < 40 && value != 0x1014; i++) {
        sleep_ms(50);
        alGetSourceiv(sources[1], 0x1010, &value);
        if (i == 0) CHECK(value == 0x1012);
    }
    CHECK(value == 0x1014);
    CHECK(track_pos == track_values);
    CHECK(alGetError() == 0);

    /* Capture has no device on the null backend; it must fail cleanly. */
    if (!alCaptureInit_EXT(0x1101, 8000, 1024)) {
        short data[64];
        CHECK(alCaptureGetData_EXT(data, sizeof(data), 0x1101, 8000) == 0);
    }

    alDeleteSources(2, sources);
    alDeleteBuffers(1, &buffer);
    alcMakeContextCurrent(NULL);
    alcDestroyContext(context);
    alcCloseDevice(device);
    printf("PASS openal_shim_test (%d callback calls)\n", callback_calls);
    return 0;
}
