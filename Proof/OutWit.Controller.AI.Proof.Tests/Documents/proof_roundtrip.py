"""Reads value documents of the proof vocabulary through its Python binding and writes them back.

The value documents come on standard input as one JSON list; each is read with the binding's
from_value_document and written again with the object's to_json. The result goes to standard
output as one JSON list of {"type", "value"}. The binding's folder is the first argument.
"""
import json
import sys

# The binding's folder is the repository's: nothing is written into it.
sys.dont_write_bytecode = True
sys.path.insert(0, sys.argv[1])

import proof_documents  # noqa: E402

documents = json.load(sys.stdin)
out = []
for document in documents:
    value = proof_documents.from_value_document(document)
    out.append({"type": document["type"], "value": value.to_json()})

json.dump(out, sys.stdout)
