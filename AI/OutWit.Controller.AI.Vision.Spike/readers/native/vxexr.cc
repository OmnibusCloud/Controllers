// A small C surface over tinyexr 1.0.13 for P/Invoke: open a scanline EXR, list its channels,
// copy one channel out as float32 (half is widened exactly, uint is converted), close it.

#if defined(_WIN32)
#ifndef NOMINMAX
#define NOMINMAX
#endif
#define VX_API extern "C" __declspec(dllexport)
#else
#define VX_API extern "C" __attribute__((visibility("default")))
#endif

#include <cstdlib>
#include <cstring>

#define TINYEXR_IMPLEMENTATION
#include "tinyexr.h"

namespace {

struct VxFile {
    EXRHeader header;
    EXRImage image;
    int* source_types;
};

void copy_text(const char* text, char* buffer, int length) {
    if (buffer == nullptr || length <= 0) {
        return;
    }
    std::strncpy(buffer, text != nullptr ? text : "", static_cast<size_t>(length - 1));
    buffer[length - 1] = '\0';
}

}  // namespace

VX_API int vx_open(const char* path, void** handle, char* error, int length) {
    *handle = nullptr;
    EXRVersion version;
    int code = ParseEXRVersionFromFile(&version, path);
    if (code != TINYEXR_SUCCESS) {
        copy_text("not an EXR file, or unreadable", error, length);
        return code;
    }
    if (version.multipart || version.non_image) {
        copy_text("multipart and deep files are not read here", error, length);
        return -100;
    }

    VxFile* file = new VxFile();
    InitEXRHeader(&file->header);
    InitEXRImage(&file->image);
    file->source_types = nullptr;

    const char* message = nullptr;
    code = ParseEXRHeaderFromFile(&file->header, &version, path, &message);
    if (code != TINYEXR_SUCCESS) {
        copy_text(message, error, length);
        FreeEXRErrorMessage(message);
        delete file;
        return code;
    }

    const int channels = file->header.num_channels;
    file->source_types = static_cast<int*>(std::malloc(sizeof(int) * (channels > 0 ? channels : 1)));
    for (int i = 0; i < channels; i++) {
        file->source_types[i] = file->header.pixel_types[i];
        if (file->header.pixel_types[i] == TINYEXR_PIXELTYPE_HALF) {
            file->header.requested_pixel_types[i] = TINYEXR_PIXELTYPE_FLOAT;
        }
    }

    code = LoadEXRImageFromFile(&file->image, &file->header, path, &message);
    if (code != TINYEXR_SUCCESS) {
        copy_text(message, error, length);
        FreeEXRErrorMessage(message);
        FreeEXRHeader(&file->header);
        std::free(file->source_types);
        delete file;
        return code;
    }
    if (file->image.images == nullptr) {
        copy_text("tiled files are not read here", error, length);
        FreeEXRImage(&file->image);
        FreeEXRHeader(&file->header);
        std::free(file->source_types);
        delete file;
        return -101;
    }

    *handle = file;
    return 0;
}

VX_API int vx_width(void* handle) { return static_cast<VxFile*>(handle)->image.width; }

VX_API int vx_height(void* handle) { return static_cast<VxFile*>(handle)->image.height; }

VX_API int vx_channel_count(void* handle) { return static_cast<VxFile*>(handle)->header.num_channels; }

VX_API int vx_compression(void* handle) { return static_cast<VxFile*>(handle)->header.compression_type; }

// Returns the channel's pixel type in the file (0 uint, 1 half, 2 float), or -1.
VX_API int vx_channel_name(void* handle, int index, char* name, int length) {
    VxFile* file = static_cast<VxFile*>(handle);
    if (index < 0 || index >= file->header.num_channels) {
        return -1;
    }
    copy_text(file->header.channels[index].name, name, length);
    return file->source_types[index];
}

VX_API int vx_channel_read(void* handle, int index, float* destination, long long count) {
    VxFile* file = static_cast<VxFile*>(handle);
    if (index < 0 || index >= file->header.num_channels) {
        return -1;
    }
    const long long pixels = static_cast<long long>(file->image.width) * file->image.height;
    if (count < pixels) {
        return -2;
    }
    const int type = file->header.pixel_types[index];
    if (type == TINYEXR_PIXELTYPE_FLOAT) {
        std::memcpy(destination, file->image.images[index], static_cast<size_t>(pixels) * sizeof(float));
        return 0;
    }
    if (type == TINYEXR_PIXELTYPE_UINT) {
        const unsigned int* source = reinterpret_cast<const unsigned int*>(file->image.images[index]);
        for (long long i = 0; i < pixels; i++) {
            destination[i] = static_cast<float>(source[i]);
        }
        return 0;
    }
    return -3;
}

VX_API void vx_close(void* handle) {
    if (handle == nullptr) {
        return;
    }
    VxFile* file = static_cast<VxFile*>(handle);
    FreeEXRImage(&file->image);
    FreeEXRHeader(&file->header);
    std::free(file->source_types);
    delete file;
}
