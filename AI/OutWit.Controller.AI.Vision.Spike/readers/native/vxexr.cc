// A small C surface over tinyexr 1.0.13 for P/Invoke: open a scanline EXR, single-part or
// multipart (Blender 5 writes a multilayer EXR as one part per pass), list the channels of all
// parts, copy one channel out as float32 (half is widened exactly, uint is converted), close it.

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
#include <string>
#include <vector>

#define TINYEXR_IMPLEMENTATION
#include "tinyexr.h"

namespace {

struct VxChannel {
    int part;
    int channel;
    int source_type;
    std::string name;
};

struct VxFile {
    int part_count = 0;
    EXRHeader** headers = nullptr;
    EXRImage* images = nullptr;
    bool loaded = false;
    std::vector<VxChannel> channels;
};

void copy_text(const char* text, char* buffer, int length) {
    if (buffer == nullptr || length <= 0) {
        return;
    }
    std::strncpy(buffer, text != nullptr ? text : "", static_cast<size_t>(length - 1));
    buffer[length - 1] = '\0';
}

void release(VxFile* file) {
    if (file == nullptr) {
        return;
    }
    for (int p = 0; p < file->part_count; p++) {
        if (file->images != nullptr && file->loaded) {
            FreeEXRImage(&file->images[p]);
        }
        if (file->headers != nullptr && file->headers[p] != nullptr) {
            FreeEXRHeader(file->headers[p]);
            std::free(file->headers[p]);
        }
    }
    std::free(file->headers);
    std::free(file->images);
    delete file;
}

int fail(VxFile* file, const char* message, char* error, int length, int code) {
    copy_text(message, error, length);
    release(file);
    return code;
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
    if (version.non_image) {
        copy_text("deep files are not read here", error, length);
        return -100;
    }

    VxFile* file = new VxFile();
    const char* message = nullptr;
    if (version.multipart) {
        code = ParseEXRMultipartHeaderFromFile(&file->headers, &file->part_count, &version, path, &message);
        if (code != TINYEXR_SUCCESS) {
            std::string text = message != nullptr ? message : "multipart header";
            FreeEXRErrorMessage(message);
            return fail(file, text.c_str(), error, length, code);
        }
    } else {
        file->part_count = 1;
        file->headers = static_cast<EXRHeader**>(std::calloc(1, sizeof(EXRHeader*)));
        file->headers[0] = static_cast<EXRHeader*>(std::malloc(sizeof(EXRHeader)));
        InitEXRHeader(file->headers[0]);
        code = ParseEXRHeaderFromFile(file->headers[0], &version, path, &message);
        if (code != TINYEXR_SUCCESS) {
            std::string text = message != nullptr ? message : "header";
            FreeEXRErrorMessage(message);
            return fail(file, text.c_str(), error, length, code);
        }
    }

    for (int p = 0; p < file->part_count; p++) {
        EXRHeader* header = file->headers[p];
        if (header->tiled) {
            return fail(file, "tiled files are not read here", error, length, -101);
        }
        for (int c = 0; c < header->num_channels; c++) {
            std::string name = header->channels[c].name;
            if (name.find('.') == std::string::npos && header->name[0] != '\0') {
                name = std::string(header->name) + "." + name;
            }
            file->channels.push_back({p, c, header->pixel_types[c], name});
            if (header->pixel_types[c] == TINYEXR_PIXELTYPE_HALF) {
                header->requested_pixel_types[c] = TINYEXR_PIXELTYPE_FLOAT;
            }
        }
    }

    file->images = static_cast<EXRImage*>(std::calloc(static_cast<size_t>(file->part_count), sizeof(EXRImage)));
    for (int p = 0; p < file->part_count; p++) {
        InitEXRImage(&file->images[p]);
    }
    if (version.multipart) {
        code = LoadEXRMultipartImageFromFile(
            file->images, const_cast<const EXRHeader**>(file->headers),
            static_cast<unsigned int>(file->part_count), path, &message);
    } else {
        code = LoadEXRImageFromFile(&file->images[0], file->headers[0], path, &message);
    }
    if (code != TINYEXR_SUCCESS) {
        std::string text = message != nullptr ? message : "pixels";
        FreeEXRErrorMessage(message);
        return fail(file, text.c_str(), error, length, code);
    }
    file->loaded = true;

    *handle = file;
    return 0;
}

VX_API int vx_width(void* handle) { return static_cast<VxFile*>(handle)->images[0].width; }

VX_API int vx_height(void* handle) { return static_cast<VxFile*>(handle)->images[0].height; }

VX_API int vx_part_count(void* handle) { return static_cast<VxFile*>(handle)->part_count; }

VX_API int vx_channel_count(void* handle) { return static_cast<int>(static_cast<VxFile*>(handle)->channels.size()); }

VX_API int vx_compression(void* handle) { return static_cast<VxFile*>(handle)->headers[0]->compression_type; }

// Returns the channel's pixel type in the file (0 uint, 1 half, 2 float), or -1.
VX_API int vx_channel_name(void* handle, int index, char* name, int length) {
    VxFile* file = static_cast<VxFile*>(handle);
    if (index < 0 || index >= static_cast<int>(file->channels.size())) {
        return -1;
    }
    copy_text(file->channels[index].name.c_str(), name, length);
    return file->channels[index].source_type;
}

VX_API int vx_channel_read(void* handle, int index, float* destination, long long count) {
    VxFile* file = static_cast<VxFile*>(handle);
    if (index < 0 || index >= static_cast<int>(file->channels.size())) {
        return -1;
    }
    const VxChannel& channel = file->channels[index];
    const EXRImage& image = file->images[channel.part];
    const long long pixels = static_cast<long long>(image.width) * image.height;
    if (count < pixels || image.images == nullptr) {
        return -2;
    }
    const int type = file->headers[channel.part]->pixel_types[channel.channel];
    if (type == TINYEXR_PIXELTYPE_FLOAT) {
        std::memcpy(destination, image.images[channel.channel], static_cast<size_t>(pixels) * sizeof(float));
        return 0;
    }
    if (type == TINYEXR_PIXELTYPE_UINT) {
        const unsigned int* source = reinterpret_cast<const unsigned int*>(image.images[channel.channel]);
        for (long long i = 0; i < pixels; i++) {
            destination[i] = static_cast<float>(source[i]);
        }
        return 0;
    }
    return -3;
}

VX_API void vx_close(void* handle) {
    release(static_cast<VxFile*>(handle));
}
