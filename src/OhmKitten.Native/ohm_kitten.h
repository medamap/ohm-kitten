#ifndef OHM_KITTEN_H
#define OHM_KITTEN_H

#include <stddef.h>
#include <stdint.h>

#ifdef __cplusplus
extern "C" {
#endif

#ifdef _WIN32
#define OHM_CALL __cdecl
#else
#define OHM_CALL
#endif

enum {
    OHM_OK = 0,
    OHM_DIAGNOSTICS = 1,
    OHM_INVALID_ARGUMENT = 2,
    OHM_INTERNAL_ERROR = 3
};

typedef struct {
    const uint8_t *bytes;
    size_t length;
    uint16_t address;
} ohm_image;

typedef struct {
    const char *code;
    const char *message;
    const char *source_name; /* NULL if no location; line and column then zero */
    int32_t line;
    int32_t column;
} ohm_diagnostic;

typedef struct {
    const ohm_image *images;
    size_t image_count;
    const ohm_diagnostic *diagnostics;
    size_t diagnostic_count;
} ohm_result;

/* Borrowed NUL-terminated UTF-8 inputs, valid through this call.
 * source is required; NULL name selects "main". Each call is independent.
 * Pass a writable output slot. OK returns placed images (possibly empty);
 * DIAGNOSTICS returns only diagnostics (UTF-8 strings, 1-based locations).
 * Other statuses set *out_result to NULL when the slot is supplied. */
int32_t OHM_CALL ohm_assemble(const char *source, const char *name,
                              const ohm_result **out_result);

/* Release each returned result exactly once. NULL is safe. All nested data
 * belongs to the result and expires here. Never free individual fields. */
void OHM_CALL ohm_free(const ohm_result *result);

#ifdef __cplusplus
}
#endif
#endif
