# SPDX-License-Identifier: Apache-2.0
# Copyright (c) 2026 Amir Farhadi

"""Document Ingestion Service for raw corporate PDF safety manuals and SOPs.

Extracts text, table data, and hierarchical sections from raw enterprise PDFs,
producing semantically enriched chunks and index metadata for RAG compliance auditing.
"""

from pathlib import Path
import json
import re
from typing import Any, Dict, List, Optional
from pypdf import PdfReader


class PdfIngestionService:
    """Parses raw maritime HSE PDF documents into structured semantic chunks."""

    def __init__(self, raw_documents_dir: Optional[Path] = None, output_index_path: Optional[Path] = None):
        self.raw_documents_dir = raw_documents_dir or Path("data/synthetic_raw/documents")
        self.output_index_path = output_index_path or Path("data/synthetic_extracted/synthetic_sop_index.json")

    def extract_text_from_pdf(self, pdf_path: Path) -> str:
        """Extracts text page-by-page from a PDF file."""
        reader = PdfReader(str(pdf_path))
        pages_text = []
        for page_idx, page in enumerate(reader.pages):
            text = page.extract_text() or ""
            pages_text.append(text)
        return "\n\n".join(pages_text)

    def parse_document_metadata(self, full_text: str, filename: str) -> Dict[str, str]:
        """Extracts document identifier, revision, and standard references."""
        meta = {
            "document_title": filename,
            "document_id": filename.replace(".pdf", ""),
            "revision": "01.00",
            "effective_date": "2026-09-01",
            "governing_standards": "ISO 45001:2018 / Finnish Työturvallisuuslaki",
        }

        doc_id_match = re.search(r"Document Identifier:\s*([A-Z0-9_-]+)", full_text)
        if doc_id_match:
            meta["document_id"] = doc_id_match.group(1).strip()

        rev_match = re.search(r"Revision:\s*([0-9.]+)", full_text)
        if rev_match:
            meta["revision"] = rev_match.group(1).strip()

        date_match = re.search(r"Effective Date:\s*([0-9-]+)", full_text)
        if date_match:
            meta["effective_date"] = date_match.group(1).strip()

        standards_match = re.search(r"Governing Standards:\s*([^\n]+)", full_text)
        if standards_match:
            meta["governing_standards"] = standards_match.group(1).strip()

        return meta

    def chunk_pdf_content(self, full_text: str, filename: str) -> List[Dict[str, Any]]:
        """Splits extracted PDF text into semantically distinct section chunks."""
        meta = self.parse_document_metadata(full_text, filename)
        doc_id = meta["document_id"]

        # Split on major numbered section headers: e.g. "1. Executive...", "3.1 Leading..."
        section_pattern = re.compile(
            r"(?=(?:^|\n)(?:(?:SECTION\s+)?([0-9]+(?:\.[0-9]+)*)\.?\s+([A-Za-z0-9\(\)\s/&–\-,]+)(?:\n|$)))",
            re.MULTILINE
        )

        matches = list(section_pattern.finditer(full_text))
        chunks = []

        if not matches:
            # Fallback: single chunk if no section headers matched
            chunks.append({
                "chunk_id": f"{doc_id}_FULL",
                "document_title": filename,
                "document_id": doc_id,
                "clause_citation": doc_id,
                "section_title": "Full Document Text",
                "standard_reference": meta["governing_standards"],
                "hierarchy_level": "AdministrativeControls",
                "content": full_text.strip(),
            })
            return chunks

        for i, match in enumerate(matches):
            start_pos = match.start()
            end_pos = matches[i + 1].start() if i + 1 < len(matches) else len(full_text)
            section_raw = full_text[start_pos:end_pos].strip()

            header_match = re.match(r"(?:SECTION\s+)?([0-9]+(?:\.[0-9]+)*)\.?\s+([^\n]+)", section_raw)
            if header_match:
                section_num = header_match.group(1).strip()
                section_name = header_match.group(2).strip()
            else:
                section_num = f"SEC-{i+1}"
                section_name = f"Section {i+1}"

            # Clean header from body
            body = section_raw[header_match.end():].strip() if header_match else section_raw

            if len(body) < 15:
                continue

            # Infer Hierarchy of Controls level
            hierarchy = "AdministrativeControls"
            body_lower = section_raw.lower()
            if "elimination" in body_lower:
                hierarchy = "Elimination"
            elif "substitution" in body_lower:
                hierarchy = "Substitution"
            elif "engineering" in body_lower or "guardrail" in body_lower or "barrier" in body_lower or "ventilation" in body_lower:
                hierarchy = "EngineeringControls"
            elif "personal protective" in body_lower or "ppe" in body_lower or "harness" in body_lower:
                hierarchy = "PersonalProtectiveEquipment"

            chunk_id = f"{doc_id}_SEC_{section_num.replace('.', '_')}"
            chunks.append({
                "chunk_id": chunk_id,
                "document_title": filename,
                "document_id": doc_id,
                "clause_citation": f"{doc_id} Section {section_num}",
                "section_title": section_name,
                "standard_reference": meta["governing_standards"],
                "hierarchy_level": hierarchy,
                "content": f"{section_num} {section_name}\n\n{body}",
            })

        return chunks

    def ingest_all_documents(self) -> List[Dict[str, Any]]:
        """Processes all raw PDF documents in the raw_documents_dir."""
        all_chunks = []
        pdf_files = sorted(list(self.raw_documents_dir.glob("*.pdf")))

        if not pdf_files:
            print(f"No PDF files found in {self.raw_documents_dir}")
            return all_chunks

        for pdf_path in pdf_files:
            print(f"Ingesting raw PDF: {pdf_path.name}...")
            text = self.extract_text_from_pdf(pdf_path)
            chunks = self.chunk_pdf_content(text, pdf_path.name)
            print(f"  Extracted {len(chunks)} semantic chunks from {pdf_path.name}")
            all_chunks.extend(chunks)

        self.output_index_path.parent.mkdir(parents=True, exist_ok=True)
        payload = {
            "metadata": {
                "system": "Apex Marine HSE Intelligence Subsystem",
                "version": "1.0.0",
                "total_chunks": len(all_chunks),
                "source_directory": str(self.raw_documents_dir),
            },
            "chunks": all_chunks,
        }

        self.output_index_path.write_text(json.dumps(payload, indent=2, ensure_ascii=False), encoding="utf-8")
        print(f"Successfully generated synthetic SOP index at: {self.output_index_path} ({len(all_chunks)} chunks)")
        return all_chunks


def main():
    service = PdfIngestionService()
    service.ingest_all_documents()


if __name__ == "__main__":
    main()
