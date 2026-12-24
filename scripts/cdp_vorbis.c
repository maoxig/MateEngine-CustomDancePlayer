// Build with scripts/Build-Vorbis.ps1. Only expose bounded, interleaved PCM reads.
#include <stdio.h>
#include <wchar.h>
#define STB_VORBIS_MAX_CHANNELS 2
#define STB_VORBIS_NO_PUSHDATA_API
#include "stb_vorbis.c"

__declspec(dllexport) stb_vorbis *cdp_open(const wchar_t *path, int *channels, int *rate, int *frames)
{
    FILE *source = _wfopen(path, L"rb");
    if (!source) return NULL;
    stb_vorbis *v = stb_vorbis_open_file(source, 1, NULL, NULL);
    if (!v) return NULL;
    stb_vorbis_info info = stb_vorbis_get_info(v);
    stb_vorbis_int64 count = stb_vorbis_stream_length_in_samples64(v);
    if (info.channels < 1 || info.channels > 2 || info.sample_rate < 8000 || info.sample_rate > 96000 ||
        count <= 0 || count > 67108864 / info.channels) {
        stb_vorbis_close(v);
        return NULL;
    }
    *channels = info.channels;
    *rate = (int)info.sample_rate;
    *frames = (int)count;
    return v;
}

__declspec(dllexport) int cdp_read(stb_vorbis *v, short *samples, int capacity)
{
    int channels = stb_vorbis_get_info(v).channels;
    return stb_vorbis_get_samples_short_interleaved(v, channels, samples, capacity) * channels;
}

__declspec(dllexport) void cdp_close(stb_vorbis *v) { stb_vorbis_close(v); }
