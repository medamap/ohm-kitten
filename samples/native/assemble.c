#include "ohm_kitten.h"
#include <stdio.h>

int main(void)
{
    const ohm_result *result;
    int status = ohm_assemble("ORG $8000\nLD A,42\nRET\n", "demo.asm", &result);
    if (!result) {
        fprintf(stderr, "ohm_assemble failed (%d)\n", status);
        return status;
    }

    for (size_t i = 0; i < result->diagnostic_count; ++i) {
        const ohm_diagnostic *d = &result->diagnostics[i];
        if (d->source_name)
            fprintf(stderr, "%s:%d:%d: ", d->source_name, d->line, d->column);
        fprintf(stderr, "[%s] %s\n", d->code, d->message);
    }
    for (size_t i = 0; i < result->image_count; ++i) {
        const ohm_image *image = &result->images[i];
        printf("%04X:", (unsigned)image->address);
        for (size_t j = 0; j < image->length; ++j)
            printf(" %02X", (unsigned)image->bytes[j]);
        putchar('\n');
    }
    ohm_free(result);
    return status;
}
