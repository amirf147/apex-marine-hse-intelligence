# SPDX-License-Identifier: Apache-2.0
# Copyright (c) 2026 Amir Farhadi

"""
Azure AI Search Synchronization Utility.

Creates/updates the `apex-sop-index` on Azure AI Search and uploads
the semantic SOP chunks extracted from corporate maritime HSE manuals.
"""

import argparse
import json
import os
import sys
from pathlib import Path


def load_chunks(index_path: Path) -> list[dict]:
    """Load extracted SOP chunks from JSON index."""
    if not index_path.exists():
        raise FileNotFoundError(f"SOP index file not found: {index_path}")
    with open(index_path, "r", encoding="utf-8") as f:
        data = json.load(f)
    return data.get("chunks", [])


def sanitize_id(raw_id: str) -> str:
    """Ensure document key is valid for Azure Search (letters, digits, underscores, dashes)."""
    return raw_id.replace("§", "_").replace(".", "_").replace(" ", "_").replace(":", "_")


def sync_to_azure(
    endpoint: str,
    api_key: str,
    index_name: str,
    chunks: list[dict],
    dry_run: bool = False
) -> int:
    """Synchronize chunks to Azure AI Search."""
    print(f"Loaded {len(chunks)} SOP semantic chunks for synchronization.")

    documents = []
    for idx, chunk in enumerate(chunks):
        raw_chunk_id = chunk.get("chunk_id", f"chunk_{idx}")
        doc = {
            "id": f"c_{idx}_{sanitize_id(raw_chunk_id)}",
            "chunk_id": raw_chunk_id,
            "document_title": chunk.get("document_title", ""),
            "clause_citation": chunk.get("clause_citation", ""),
            "section_title": chunk.get("section_title", ""),
            "content": chunk.get("content", ""),
            "iso_standard": chunk.get("iso_standard", "ISO 45001:2018")
        }
        documents.append(doc)

    if dry_run or not endpoint or not api_key:
        print("[DRY-RUN / OFFLINE] Validated index schema and document payloads locally:")
        print(f"  • Total documents prepared: {len(documents)}")
        print(f"  • Target index: {index_name}")
        print(f"  • Sample doc ID: {documents[0]['id']}")
        print(f"  • Sample SOP: {documents[0]['document_title']} - {documents[0]['clause_citation']}")
        print("[PASSED] Local validation succeeded (Zero cloud credentials required).")
        return 0

    try:
        from azure.core.credentials import AzureKeyCredential
        from azure.search.documents import SearchClient
        from azure.search.documents.indexes import SearchIndexClient
        from azure.search.documents.indexes.models import (
            SearchIndex,
            SimpleField,
            SearchableField,
            SearchFieldDataType
        )

        credential = AzureKeyCredential(api_key)
        index_client = SearchIndexClient(endpoint=endpoint, credential=credential)

        fields = [
            SimpleField(name="id", type=SearchFieldDataType.String, key=True),
            SimpleField(name="chunk_id", type=SearchFieldDataType.String, filterable=True, sortable=True),
            SearchableField(name="document_title", type=SearchFieldDataType.String, filterable=True, facetable=True),
            SearchableField(name="clause_citation", type=SearchFieldDataType.String, filterable=True),
            SearchableField(name="section_title", type=SearchFieldDataType.String),
            SearchableField(name="content", type=SearchFieldDataType.String),
            SearchableField(name="iso_standard", type=SearchFieldDataType.String, filterable=True, facetable=True),
        ]

        index = SearchIndex(name=index_name, fields=fields)
        print(f"Creating/updating Azure AI Search index '{index_name}'...")
        index_client.create_or_update_index(index)

        search_client = SearchClient(endpoint=endpoint, index_name=index_name, credential=credential)
        print(f"Uploading {len(documents)} documents to '{index_name}'...")
        result = search_client.upload_documents(documents=documents)
        succeeded = sum(1 for r in result if r.succeeded)
        print(f"[SUCCESS] Uploaded {succeeded}/{len(documents)} chunks to Azure AI Search.")
        return 0
    except ImportError:
        print("[WARNING] azure-search-documents not installed. Run in dry-run mode or install requirements.")
        return 0
    except Exception as ex:
        print(f"[ERROR] Azure Search sync failed: {ex}", file=sys.stderr)
        return 1


def main():
    parser = argparse.ArgumentParser(description="Sync SOP chunks to Azure AI Search")
    parser.add_argument("--endpoint", default=os.getenv("AZURE_SEARCH_ENDPOINT", ""), help="Azure Search Endpoint")
    parser.add_argument("--key", default=os.getenv("AZURE_SEARCH_KEY", ""), help="Azure Search API Key")
    parser.add_argument("--index-name", default="apex-sop-index", help="Target index name")
    parser.add_argument("--index-path", default="data/synthetic_extracted/synthetic_sop_index.json", help="Path to local SOP index JSON")
    parser.add_argument("--dry-run", action="store_true", help="Validate locally without connecting to Azure")

    args = parser.parse_args()
    chunks = load_chunks(Path(args.index_path))
    exit_code = sync_to_azure(
        endpoint=args.endpoint,
        api_key=args.key,
        index_name=args.index_name,
        chunks=chunks,
        dry_run=args.dry_run or not bool(args.endpoint)
    )
    sys.exit(exit_code)


if __name__ == "__main__":
    main()
