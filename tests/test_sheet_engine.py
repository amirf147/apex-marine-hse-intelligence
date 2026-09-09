# SPDX-License-Identifier: Apache-2.0
# Copyright (c) 2026 Amir Farhadi
"""
Unit tests for HseSheetEngine spreadsheet manipulation (CLM-001 & CLM-002)
"""

import os
import openpyxl
import pytest

from src.models.hse_entities import (
    HierarchyOfControlsEnum,
    IndicatorCategoryEnum,
    LaggingIndicatorRecord,
    LeadingIndicatorRecord,
    MonthlySubcontractorKpi,
    RiskSeverityEnum,
    ValidatedSafetyEvent,
)
from src.services.sheet_engine import HseSheetEngine


def test_sheet_engine_initialization():
    engine = HseSheetEngine()
    assert "Cover sheet" in engine.wb.sheetnames
    assert "SUMMARY" in engine.wb.sheetnames
    assert "Sub 1" in engine.wb.sheetnames
    assert "Sub25" in engine.wb.sheetnames


def test_dynamic_subcontractor_tab_resolution():
    """Verifies Claim CLM-002: Dynamic Subcontractor Routing to Sub 1..Sub 25."""
    engine = HseSheetEngine()

    tab1 = engine.resolve_subcontractor_tab("Nordic Marine Electrical Oy")
    assert tab1 == "Sub 1"

    tab2 = engine.resolve_subcontractor_tab("Baltic Insulation & HVAC Ltd")
    assert tab2 == "Sub 2"
    assert tab1 != tab2

    # Querying the same subcontractor returns the same tab
    tab1_repeat = engine.resolve_subcontractor_tab("Nordic Marine Electrical Oy")
    assert tab1_repeat == tab1


def test_row_index_calculation():
    # Year 1 (Rows 6-17)
    assert HseSheetEngine.get_row_index(1, 1) == 6
    assert HseSheetEngine.get_row_index(1, 12) == 17

    # Year 2 (Rows 19-30)
    assert HseSheetEngine.get_row_index(2, 1) == 19
    assert HseSheetEngine.get_row_index(2, 12) == 30

    # Year 3 (Rows 32-43)
    assert HseSheetEngine.get_row_index(3, 1) == 32
    assert HseSheetEngine.get_row_index(3, 12) == 43

    with pytest.raises(ValueError):
        HseSheetEngine.get_row_index(4, 1)

    with pytest.raises(ValueError):
        HseSheetEngine.get_row_index(1, 13)


def test_formula_preservation_on_write(tmp_path):
    """
    Verifies Claim CLM-001: Writing data cells preserves all embedded Excel formulas.
    """
    engine = HseSheetEngine()
    ws = engine.wb["Sub 1"]

    # Verify initial formulas exist
    row = 6
    assert ws[f"N{row}"].value is not None
    assert str(ws[f"N{row}"].value).startswith("=")
    assert str(ws[f"R{row}"].value).startswith("=")
    assert str(ws[f"Z{row}"].value).startswith("=")
    assert str(ws[f"AA{row}"].value).startswith("=")
    assert str(ws[f"AB{row}"].value).startswith("=")

    # Write a monthly KPI record
    kpi = MonthlySubcontractorKpi(
        project_name="Hull S-1048",
        subcontractor_name="Nordic Marine Electrical Oy",
        subcontractor_tab="Sub 1",
        year_index=1,
        month_index=1,
        working_hours=12500.0,
        leading=LeadingIndicatorRecord(audits=1, hazard_observations=8, near_misses=2),
        lagging=LaggingIndicatorRecord(first_aid=1, medical_treatment=0, lost_time_incidents=0),
    )

    result_msg = engine.write_monthly_kpi(kpi)
    assert "Updated Sub 1 Row 6" in result_msg

    # Verify data cells were updated
    assert ws[f"M{row}"].value == 12500.0
    assert ws[f"E{row}"].value == 1
    assert ws[f"I{row}"].value == 8
    assert ws[f"J{row}"].value == 2
    assert ws[f"O{row}"].value == 1

    # Verify formula cells were NOT overwritten
    assert str(ws[f"N{row}"].value).startswith("=")
    assert str(ws[f"R{row}"].value).startswith("=")
    assert str(ws[f"Z{row}"].value).startswith("=")
    assert str(ws[f"AA{row}"].value).startswith("=")
    assert str(ws[f"AB{row}"].value).startswith("=")

    # Save to temp path and verify file can be re-opened
    temp_file = os.path.join(tmp_path, "test_output.xlsx")
    saved_path = engine.save_workbook(temp_file)
    assert os.path.exists(saved_path)

    wb_reloaded = openpyxl.load_workbook(saved_path, data_only=False)
    ws_reloaded = wb_reloaded["Sub 1"]
    assert ws_reloaded[f"M{row}"].value == 12500.0
    assert str(ws_reloaded[f"AB{row}"].value).startswith("=")


def test_custom_template_schema_driven_population(tmp_path):
    """
    Verifies modularity: UniversalSheetEngine successfully populates a custom schema.
    """
    from src.models.hse_entities import SpreadsheetTemplateSchema
    from src.services.sheet_engine import UniversalSheetEngine

    # Create a minimal custom workbook
    custom_wb = openpyxl.Workbook()
    ws = custom_wb.active
    ws.title = "Custom_Contractor_Log"
    # Row 5 is header, Row 6 is Month 1
    ws["A6"] = "January"
    ws["C6"] = "=SUM(D6:E6)"  # formula cell

    custom_wb_path = os.path.join(tmp_path, "custom_template.xlsx")
    custom_wb.save(custom_wb_path)

    # Define dynamic schema
    custom_schema = SpreadsheetTemplateSchema(
        template_name="Custom Industrial Safety Log",
        template_path=custom_wb_path,
        month_row_offset=6,
        sheet_routing_mode="single_sheet",
        sheet_names=["Custom_Contractor_Log"],
        column_mapping={"audits": "D", "hazard_observations": "E", "working_hours": "B"},
        protected_formula_columns=["C"],
    )

    engine = UniversalSheetEngine(schema=custom_schema)
    assert engine.schema.template_name == "Custom Industrial Safety Log"
    assert "Custom_Contractor_Log" in engine.wb.sheetnames

    # Apply event
    event = ValidatedSafetyEvent(
        event_id="EVT-CUSTOM-001",
        observation_id="OBS-CUSTOM-001",
        project_name="Commercial Site Beta",
        subcontractor_name="Custom Vendor LLC",
        subcontractor_tab="Custom_Contractor_Log",
        year_index=1,
        month_index=1,
        category=IndicatorCategoryEnum.LEADING,
        kpi_field="hazard_observations",
        risk_severity=RiskSeverityEnum.LOW,
        sop_clause_citation="ISO 45001 Sec 6.1",
    )

    engine.apply_validated_event(event)
    assert engine.wb["Custom_Contractor_Log"]["E6"].value == 1
    # Verify formula untouched
    assert str(engine.wb["Custom_Contractor_Log"]["C6"].value) == "=SUM(D6:E6)"

