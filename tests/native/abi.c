#include "ohm_kitten.h"
#include <assert.h>
#include <string.h>

int main(void)
{
    const ohm_result *first;
    const ohm_result *result;
    const char *source = "ORG $8000\nHERE: LD A,42\nRET\n";
    const uint8_t expected[] = {0x3e, 0x2a, 0xc9};
    assert(ohm_assemble(source, NULL, &first) == OHM_OK);
    assert(first && first->image_count == 1 && first->diagnostic_count == 0);
    assert(!first->diagnostics && first->images[0].address == 0x8000);
    assert(first->images[0].length == sizeof expected);

    const char *name = "診断.asm";
    assert(ohm_assemble("ORG $3000\nFOO A,B\nRET\n", name, &result) == OHM_DIAGNOSTICS);
    assert(result && !result->images && result->image_count == 0);
    assert(result->diagnostic_count > 0);
    const ohm_diagnostic *d = result->diagnostics;
    assert(strcmp(d->code, "OHM-SYN-001") == 0 && strlen(d->message) > 0);
    assert(strcmp(d->source_name, name) == 0 && d->line == 2 && d->column > 0);
    ohm_free(result);

    /* Symbols and result storage are independent across calls. */
    assert(ohm_assemble("ORG $8000\nJP HERE\n", NULL, &result) == OHM_DIAGNOSTICS);
    assert(result->diagnostic_count && !result->image_count);
    ohm_free(result);
    assert(ohm_assemble(source, NULL, &result) == OHM_OK);
    ohm_free(result);
    assert(memcmp(first->images[0].bytes, expected, sizeof expected) == 0);

    result = first;
    assert(ohm_assemble(NULL, NULL, &result) == OHM_INVALID_ARGUMENT && !result);
    assert(ohm_assemble("\xff", NULL, &result) == OHM_INVALID_ARGUMENT && !result);
    assert(ohm_assemble("", " ", &result) == OHM_INVALID_ARGUMENT && !result);
    assert(ohm_assemble("", NULL, NULL) == OHM_INVALID_ARGUMENT);
    ohm_free(NULL);
    ohm_free(first);
    return 0;
}
