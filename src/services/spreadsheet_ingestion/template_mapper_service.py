# SPDX-License-Identifier: Apache-2.0
# Copyright (c) 2026 Amir Farhadi

"""Spreadsheet Ingestion & Topology Mapping Service for Maritime HSE Workbooks.

Inspects raw enterprise Excel workbooks, dynamically discovers sheet topologies,
data entry zones, header coordinates, and formula relationships, and emits
declarative JSON schema configurations for automated multi-agent intake.
"""

from pathlib import Path
import json
from typing import Any, Dict, List, Optional
import openpyxl


class SpreadsheetTemplateMapperService:
    """Discovers and maps spreadsheet layout, formula cells, and indicator coordinates."""

    def __init__(self, template_path: Optional[Path] = None, output_schema_path: Optional[Path] = None):
        self.template_path = template_path or Path("data/synthetic_raw/templates/Apex_Maritime_HSE_Monthly_Template.xlsx")
        self.output_schema_path = output_schema_path or Path("config/synthetic_spreadsheet_schema.json")

    def inspect_workbook_topology(self, wb: openpyxl.Workbook) -> Dict[str, Any]:
        """Categorizes sheet names into dashboard, event register, and subcontractor returns."""
        sheet_names = wb.sheetnames
        topology = {
            "dashboard_sheet": None,
            "event_register_sheet": None,
            "subcontractor_sheets": [],
        }

        for name in sheet_names:
            upper_name = name.upper()
            if "DASHBOARD" in upper_name or "SUMMARY" in upper_name:
                topology["dashboard_sheet"] = name
            elif "EVENT" in upper_name or "REGISTER" in upper_name:
                topology["event_register_sheet"] = name
            elif name.startswith("SUB-") or name.startswith("Sub"):
                topology["subcontractor_sheets"].append(name)

        return topology

    def discover_subcontractor_cell_mapping(self, ws: openpyxl.worksheet.worksheet.Worksheet) -> Dict[str, Any]:
        """Scans a subcontractor sheet to discover cell coordinates for all indicators."""
        mapping = {
            "metadata": {
                "subcontractor_name_cell": "A1",
                "trade_cell": "B2",
                "month_cell": "D2",
                "project_cell": "B3",
                "status_cell": "D3",
            },
            "exposure_hours": {
                "direct_hours_cell": None,
                "subcontracted_hours_cell": None,
                "total_exposure_hours_cell": None,
                "headcount_cell": None,
            },
            "proactive_indicators": {},
            "lagging_indicators": {},
            "corrective_actions": {},
            "formula_cells": [],
        }

        # Scan rows 1 to 40 in columns A and C
        for row in range(1, 42):
            label_cell = ws.cell(row=row, column=1)
            val_cell = ws.cell(row=row, column=3)
            label = str(label_cell.value or "").strip().lower()
            cell_coord = f"C{row}"
            raw_val = str(val_cell.value or "")

            if raw_val.startswith("="):
                mapping["formula_cells"].append({
                    "coordinate": cell_coord,
                    "formula": raw_val,
                    "label": label_cell.value,
                })

            # Zone A: Exposure
            if "direct company employee" in label or "direct employee" in label:
                mapping["exposure_hours"]["direct_hours_cell"] = cell_coord
            elif "subcontracted / temporary" in label or "subcontractor" in label and "hours" in label:
                mapping["exposure_hours"]["subcontracted_hours_cell"] = cell_coord
            elif "total monthly exposure" in label or "total exposure" in label:
                mapping["exposure_hours"]["total_exposure_hours_cell"] = cell_coord
            elif "average daily" in label or "headcount" in label:
                mapping["exposure_hours"]["headcount_cell"] = cell_coord

            # Zone B: Proactive
            elif "toolbox talks" in label:
                mapping["proactive_indicators"]["toolbox_talks"] = cell_coord
            elif "formal hse audits" in label or "hse audits" in label:
                mapping["proactive_indicators"]["hse_audits"] = cell_coord
            elif "job safety analyses" in label or "jsa" in label:
                mapping["proactive_indicators"]["job_safety_analysis"] = cell_coord
            elif "hazard observations" in label:
                mapping["proactive_indicators"]["hazard_observations"] = cell_coord
            elif "near-miss" in label:
                mapping["proactive_indicators"]["near_misses"] = cell_coord
            elif "tr-mittaus - correct" in label:
                mapping["proactive_indicators"]["tr_correct_items"] = cell_coord
            elif "tr-mittaus - incorrect" in label:
                mapping["proactive_indicators"]["tr_incorrect_items"] = cell_coord
            elif "calculated tr-indeksi" in label or "tr-score" in label:
                mapping["proactive_indicators"]["calculated_tr_index"] = cell_coord

            # Zone C: Lagging
            elif "first aid" in label:
                mapping["lagging_indicators"]["first_aid"] = cell_coord
            elif "medical treatment" in label:
                mapping["lagging_indicators"]["medical_treatment"] = cell_coord
            elif "restricted work" in label:
                mapping["lagging_indicators"]["restricted_work"] = cell_coord
            elif "lost time" in label and "incident" in label:
                mapping["lagging_indicators"]["lost_time_incident"] = cell_coord
            elif "total recordable" in label:
                mapping["lagging_indicators"]["total_recordable_injuries"] = cell_coord
            elif "lost workdays" in label or "sick leave" in label:
                mapping["lagging_indicators"]["lost_workdays"] = cell_coord
            elif "commuting" in label:
                mapping["lagging_indicators"]["commuting_incidents"] = cell_coord
            elif "environmental" in label:
                mapping["lagging_indicators"]["environmental_spills"] = cell_coord

            # Zone D: Corrective Actions
            elif "actions currently open" in label or "open actions" in label:
                mapping["corrective_actions"]["open_actions"] = cell_coord
            elif "actions closed" in label:
                mapping["corrective_actions"]["closed_actions"] = cell_coord
            elif "overdue corrective actions" in label:
                mapping["corrective_actions"]["overdue_actions"] = cell_coord
            elif "compliance status" in label or "safety status" in label:
                mapping["corrective_actions"]["compliance_status"] = cell_coord

        return mapping

    def discover_event_register_columns(self, ws: openpyxl.worksheet.worksheet.Worksheet) -> Dict[str, str]:
        """Discovers column coordinates for the FIELD_EVENT_REGISTER table."""
        col_mapping = {}
        for col in range(1, 15):
            header_val = ws.cell(row=3, column=col).value
            if header_val:
                col_letter = openpyxl.utils.get_column_letter(col)
                norm_key = str(header_val).strip().lower().replace(" ", "_").replace("/", "_")
                col_mapping[norm_key] = col_letter
        return col_mapping

    def generate_schema(self) -> Dict[str, Any]:
        """Reads the template workbook and produces the full declarative schema."""
        print(f"Loading workbook from: {self.template_path}...")
        wb = openpyxl.load_workbook(str(self.template_path), data_only=False)

        topology = self.inspect_workbook_topology(wb)
        print(f"Discovered topology: {topology}")

        sub_mapping = {}
        if topology["subcontractor_sheets"]:
            sample_sub_sheet = wb[topology["subcontractor_sheets"][0]]
            sub_mapping = self.discover_subcontractor_cell_mapping(sample_sub_sheet)

        event_reg_mapping = {}
        if topology["event_register_sheet"]:
            event_reg_sheet = wb[topology["event_register_sheet"]]
            event_reg_mapping = self.discover_event_register_columns(event_reg_sheet)

        schema = {
            "$schema": "https://json-schema.org/draft/2020-12/schema",
            "title": "ApexMaritimeHseWorkbookSchema",
            "description": "Declarative sheet and coordinate schema reverse-engineered from synthetic workbook template",
            "workbook_file": self.template_path.name,
            "topology": topology,
            "subcontractor_template_coordinates": sub_mapping,
            "event_register_columns": event_reg_mapping,
            "subcontractor_roster": topology["subcontractor_sheets"],
        }

        self.output_schema_path.parent.mkdir(parents=True, exist_ok=True)
        self.output_schema_path.write_text(json.dumps(schema, indent=2, ensure_ascii=False), encoding="utf-8")
        print(f"Saved declarative spreadsheet schema to: {self.output_schema_path}")
        return schema


def main():
    service = SpreadsheetTemplateMapperService()
    service.generate_schema()


if __name__ == "__main__":
    main()
