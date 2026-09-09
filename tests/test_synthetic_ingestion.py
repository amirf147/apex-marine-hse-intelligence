# SPDX-License-Identifier: Apache-2.0
# Copyright (c) 2026 Amir Farhadi

"""Verification tests for Phase 1 raw document ingestion and synthetic spreadsheet mapping."""

from pathlib import Path
import json
import pytest
import openpyxl

from src.services.document_ingestion.pdf_ingestion_service import PdfIngestionService
from src.services.spreadsheet_ingestion.template_mapper_service import SpreadsheetTemplateMapperService
from src.services.compliance_rag_service import ComplianceRagService


def test_synthetic_workbook_generation_and_topology():
    """Verifies that the synthetic template exists and contains all expected sheets and formula cells."""
    template_path = Path("data/synthetic_raw/templates/Apex_Maritime_HSE_Monthly_Template.xlsx")
    assert template_path.exists(), "Synthetic template workbook must exist"

    wb = openpyxl.load_workbook(str(template_path), data_only=False)
    expected_sheets = [
        "EXECUTIVE_DASHBOARD",
        "FIELD_EVENT_REGISTER",
        "SUB-01_AuraScaffolding",
        "SUB-02_KupittaaHvac",
        "SUB-03_BalticElectrical",
        "SUB-04_TurkuJoinery",
        "SUB-05_NordicPipe",
        "SUB-06_SkagerrakInsul",
        "SUB-07_SuomiDeck",
        "SUB-08_FinProFire",
    ]
    for s in expected_sheets:
        assert s in wb.sheetnames, f"Sheet {s} must be present in workbook"

    # Verify formula cells in a subcontractor sheet
    sub_ws = wb["SUB-01_AuraScaffolding"]
    assert str(sub_ws["C10"].value).startswith("="), "Total hours must be a formula"
    assert str(sub_ws["C21"].value).startswith("="), "TR-indeksi must be a formula"
    assert str(sub_ws["C28"].value).startswith("="), "TRI must be a formula"
    assert str(sub_ws["C37"].value).startswith("="), "Compliance status must be a formula"

    # Verify Executive Dashboard roll-up formulas
    dash_ws = wb["EXECUTIVE_DASHBOARD"]
    assert str(dash_ws["C8"].value).startswith("="), "Total project hours must be a formula"
    assert str(dash_ws["C9"].value).startswith("="), "TRIR must be a formula"
    assert str(dash_ws["C10"].value).startswith("="), "LTIFR must be a formula"
    assert str(dash_ws["C11"].value).startswith("="), "Average TR-index must be a formula"


def test_compiled_pdfs_exist_and_valid():
    """Verifies that all 3 corporate PDFs exist in data/synthetic_raw/documents/."""
    docs_dir = Path("data/synthetic_raw/documents")
    expected_pdfs = [
        "APEX-HSEP-003_Turnkey_Outfitting_HSE_Plan.pdf",
        "APEX-SOP-001_KPI_Reporting_Standard.pdf",
        "APEX-SOP-002_Observation_Investigation_Procedure.pdf",
    ]
    for pdf_name in expected_pdfs:
        pdf_path = docs_dir / pdf_name
        assert pdf_path.exists(), f"PDF {pdf_name} must exist"
        assert pdf_path.stat().st_size > 5000, f"PDF {pdf_name} must have valid content size"


def test_pdf_ingestion_service_extraction():
    """Verifies that PdfIngestionService parses the raw PDFs into semantic chunks."""
    service = PdfIngestionService()
    chunks = service.ingest_all_documents()

    assert len(chunks) >= 25, f"Expected at least 25 semantic chunks, got {len(chunks)}"

    # Check key clauses exist in the chunks
    doc_ids = {c["document_id"] for c in chunks}
    assert "APEX-SOP-001" in doc_ids
    assert "APEX-SOP-002" in doc_ids
    assert "APEX-HSEP-003" in doc_ids

    # Verify JSON output file
    output_json = Path("data/synthetic_extracted/synthetic_sop_index.json")
    assert output_json.exists(), "synthetic_sop_index.json must exist"
    data = json.loads(output_json.read_text(encoding="utf-8"))
    assert "chunks" in data
    assert len(data["chunks"]) == len(chunks)


def test_synthetic_sop_rag_querying():
    """Verifies that ComplianceRagService can query the newly ingested synthetic chunks."""
    index_path = str(Path("data/synthetic_extracted/synthetic_sop_index.json"))
    rag_service = ComplianceRagService(index_path=index_path)

    assert len(rag_service.chunks) > 0, "RAG service must load synthetic chunks"

    # Query for Hot Work rules
    hot_work_results = rag_service.query_chunks("hot work fire watch 60 minutes", limit=3)
    assert len(hot_work_results) > 0, "Should find matching chunks for hot work query"
    top_chunk = hot_work_results[0]
    assert "hot work" in top_chunk["content"].lower()

    # Query for TRIR rate calculation
    trir_results = rag_service.query_chunks("TRIR 200,000 hours rate formula", limit=3)
    assert len(trir_results) > 0, "Should find matching chunks for TRIR query"


def test_spreadsheet_template_mapper():
    """Verifies that SpreadsheetTemplateMapperService reverse-engineers the template schema."""
    service = SpreadsheetTemplateMapperService()
    schema = service.generate_schema()

    assert schema["title"] == "ApexMaritimeHseWorkbookSchema"
    assert schema["topology"]["dashboard_sheet"] == "EXECUTIVE_DASHBOARD"
    assert schema["topology"]["event_register_sheet"] == "FIELD_EVENT_REGISTER"
    assert len(schema["topology"]["subcontractor_sheets"]) == 8

    coords = schema["subcontractor_template_coordinates"]
    assert coords["exposure_hours"]["direct_hours_cell"] == "C8"
    assert coords["exposure_hours"]["total_exposure_hours_cell"] == "C10"
    assert coords["proactive_indicators"]["toolbox_talks"] == "C14"
    assert coords["proactive_indicators"]["calculated_tr_index"] == "C21"
    assert coords["lagging_indicators"]["lost_time_incident"] == "C27"
    assert coords["corrective_actions"]["compliance_status"] == "C37"

    # Check event register column discovery
    event_cols = schema["event_register_columns"]
    assert event_cols["event_id"] == "A"
    assert event_cols["status"] == "L"
