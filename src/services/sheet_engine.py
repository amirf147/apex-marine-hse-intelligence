# SPDX-License-Identifier: Apache-2.0
# Copyright (c) 2026 Amir Farhadi
"""
Universal Automated Excel Workbook Manipulation Engine for Enterprise HSE
"""

import json
import os
from datetime import datetime
from typing import Any, Dict, List, Optional, Tuple
import openpyxl

from src.models.hse_entities import (
    IndicatorCategoryEnum,
    MonthlySubcontractorKpi,
    SpreadsheetTemplateSchema,
    ValidatedSafetyEvent,
)


class UniversalSheetEngine:
    """
    Universal Excel workbook manipulation engine for enterprise HSE reporting using openpyxl.
    Driven by declarative SpreadsheetTemplateSchema configurations.
    Preserves all active Excel calculation formulas without XML corruption.
    """

    REPO_ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
    DEFAULT_SCHEMA_PATH = os.path.join(REPO_ROOT, "config", "template_schemas", "maritime_subcontractor_monthly.json")
    DEFAULT_TEMPLATE_PATH = os.path.join(REPO_ROOT, "data", "synthetic_raw", "templates", "Maritime_HSE_Subcontractor_Monthly_Template.xlsx")

    def __init__(
        self,
        template_path: Optional[str] = None,
        schema: Optional[SpreadsheetTemplateSchema] = None,
        schema_path: Optional[str] = None,
    ):
        # 1. Load schema
        if schema:
            self.schema = schema
        elif schema_path and os.path.exists(schema_path):
            with open(schema_path, "r", encoding="utf-8") as f:
                self.schema = SpreadsheetTemplateSchema.model_validate_json(f.read())
        elif os.path.exists(self.DEFAULT_SCHEMA_PATH):
            with open(self.DEFAULT_SCHEMA_PATH, "r", encoding="utf-8") as f:
                self.schema = SpreadsheetTemplateSchema.model_validate_json(f.read())
        else:
            # Fallback inline schema for benchmark APEX-SOP-001
            self.schema = SpreadsheetTemplateSchema(
                template_name="Maritime EPC Subcontractor Monthly KPI Report",
                template_path=self.DEFAULT_TEMPLATE_PATH,
                month_row_offset=6,
                sheet_routing_mode="subcontractor_tabs",
                sheet_names=[
                    "Sub 1", "Sub 2", "Sub 3", "Sub 4", "Sub 5", "Sub 6",
                    "Sub 7", "Sub 8", "Sub 9", "Sub 10", "Sub 11",
                    "Sub12", "Sub13", "Sub14", "Sub15", "Sub16", "Sub17",
                    "Sub18", "Sub19", "Sub20", "Sub21", "Sub22", "Sub23",
                    "Sub24", "Sub25"
                ],
                column_mapping={
                    "audits": "E", "training_hours": "F", "jsa_count": "G",
                    "safety_info_participants": "H", "hazard_observations": "I",
                    "near_misses": "J", "safety_walks": "K", "working_hours": "M",
                    "first_aid": "O", "medical_treatment": "P", "restricted_work": "Q",
                    "lost_workday_cases": "S", "lost_time_incidents": "S",
                    "permanent_total_disability": "T", "permanent_partial_disability": "U",
                    "fatalities": "V", "commuting_accidents": "W",
                    "environmental_accidents": "X", "sick_leave_days": "Y"
                },
                protected_formula_columns=["N", "R", "Z", "AA", "AB", "AC", "AD"],
                summary_bindings={
                    "Sub 1": 140, "Sub 2": 141, "Sub 3": 144, "Sub 4": 148, "Sub 5": 146,
                    "Sub 6": 147, "Sub 7": 149, "Sub 8": 150, "Sub 9": 142, "Sub 10": 143,
                    "Sub 11": 145, "Sub12": 151, "Sub13": 152, "Sub14": 153, "Sub15": 154,
                    "Sub16": 155, "Sub17": 156, "Sub18": 157, "Sub19": 158, "Sub20": 159,
                    "Sub21": 160, "Sub22": 161, "Sub23": 162, "Sub24": 163, "Sub25": 164
                }
            )

        # 2. Determine template file path
        if template_path:
            self.template_path = template_path
        else:
            schema_target = self.schema.template_path
            if os.path.isabs(schema_target):
                self.template_path = schema_target
            else:
                self.template_path = os.path.join(self.REPO_ROOT, schema_target)

        if not os.path.exists(self.template_path):
            raise FileNotFoundError(f"Master template workbook not found at: {self.template_path}")

        self.wb = openpyxl.load_workbook(self.template_path, data_only=False)
        self.subcontractor_registry: Dict[str, str] = {}
        self.COLUMN_MAP = self.schema.column_mapping
        self.PROTECTED_FORMULA_COLUMNS = set(self.schema.protected_formula_columns)
        self.SUB_SHEET_NAMES = self.schema.sheet_names
        self.SUMMARY_SUB_NAME_ROWS = self.schema.summary_bindings
        self._discover_subcontractor_tabs()

    def _discover_subcontractor_tabs(self) -> None:
        """Inspects existing sheets to register established subcontractor name bindings."""
        summary_ws = self.wb["SUMMARY"] if "SUMMARY" in self.wb.sheetnames else None
        for sheet_name, row in self.SUMMARY_SUB_NAME_ROWS.items():
            if summary_ws:
                name_val = summary_ws[f"AB{row}"].value
                if name_val and isinstance(name_val, str) and name_val.strip():
                    self.subcontractor_registry[name_val.strip().lower()] = sheet_name

    def resolve_subcontractor_tab(self, subcontractor_name: str) -> str:
        """
        Deterministically maps a subcontractor name to an existing or next available Sub tab.
        """
        clean_name = subcontractor_name.strip()
        lower_name = clean_name.lower()

        if lower_name in self.subcontractor_registry:
            return self.subcontractor_registry[lower_name]

        # Allocate next available Sub tab from SUB_SHEET_NAMES
        assigned_tabs = set(self.subcontractor_registry.values())
        for tab_name in self.SUB_SHEET_NAMES:
            if tab_name not in assigned_tabs and tab_name in self.wb.sheetnames:
                self.subcontractor_registry[lower_name] = tab_name
                # Set name in SUMMARY tab AB row
                if "SUMMARY" in self.wb.sheetnames and tab_name in self.SUMMARY_SUB_NAME_ROWS:
                    row = self.SUMMARY_SUB_NAME_ROWS[tab_name]
                    self.wb["SUMMARY"][f"AB{row}"] = clean_name
                return tab_name

        # Fallback to first available sheet if all mapped
        return self.SUB_SHEET_NAMES[0] if self.SUB_SHEET_NAMES else "Sub 1"

    @staticmethod
    def get_row_index(year_index: int, month_index: int, base_offset: int = 6) -> int:
        """
        Calculates the row index for a given year and month.
        Year 1 (Rows 6-17, Summary Row 18)
        Year 2 (Rows 19-30, Summary Row 31)
        Year 3 (Rows 32-43, Summary Row 44)
        """
        if year_index == 1:
            base_row = base_offset
        elif year_index == 2:
            base_row = base_offset + 13
        elif year_index == 3:
            base_row = base_offset + 26
        else:
            raise ValueError(f"Invalid year_index: {year_index}. Must be 1, 2, or 3.")

        if not (1 <= month_index <= 12):
            raise ValueError(f"Invalid month_index: {month_index}. Must be between 1 and 12.")

        return base_row + (month_index - 1)

    def write_monthly_kpi(self, kpi: MonthlySubcontractorKpi) -> str:
        """
        Writes a full monthly KPI record into the designated subcontractor tab.
        """
        tab_name = kpi.subcontractor_tab
        if tab_name not in self.wb.sheetnames:
            tab_name = self.resolve_subcontractor_tab(kpi.subcontractor_name)

        ws = self.wb[tab_name]
        row = self.get_row_index(kpi.year_index, kpi.month_index, self.schema.month_row_offset)

        # Set Subcontractor Name in SUMMARY tab
        if "SUMMARY" in self.wb.sheetnames and tab_name in self.SUMMARY_SUB_NAME_ROWS:
            sum_row = self.SUMMARY_SUB_NAME_ROWS[tab_name]
            self.wb["SUMMARY"][f"AB{sum_row}"] = kpi.subcontractor_name

        # Write working hours
        if "working_hours" in self.COLUMN_MAP:
            ws[f"{self.COLUMN_MAP['working_hours']}{row}"] = kpi.working_hours

        # Write leading indicators
        leading_dict = kpi.leading.model_dump()
        for field_name, value in leading_dict.items():
            if field_name in self.COLUMN_MAP:
                col = self.COLUMN_MAP[field_name]
                ws[f"{col}{row}"] = value

        # Write lagging indicators
        lagging_dict = kpi.lagging.model_dump()
        for field_name, value in lagging_dict.items():
            if field_name in self.COLUMN_MAP:
                col = self.COLUMN_MAP[field_name]
                ws[f"{col}{row}"] = value

        return f"Updated {tab_name} Row {row} for {kpi.subcontractor_name} (Month {kpi.month_index}, Year {kpi.year_index})"

    def apply_validated_event(self, event: ValidatedSafetyEvent) -> str:
        """
        Increments an individual safety event counter in the target subcontractor tab.
        """
        tab_name = event.subcontractor_tab
        if tab_name not in self.wb.sheetnames:
            tab_name = self.resolve_subcontractor_tab(event.subcontractor_name)

        ws = self.wb[tab_name]
        row = self.get_row_index(event.year_index, event.month_index, self.schema.month_row_offset)

        if event.kpi_field not in self.COLUMN_MAP:
            raise KeyError(f"Unknown KPI field: '{event.kpi_field}' cannot be mapped to an Excel column.")

        col = self.COLUMN_MAP[event.kpi_field]
        cell_coord = f"{col}{row}"

        current_val = ws[cell_coord].value
        if current_val is None or not isinstance(current_val, (int, float)):
            new_val = 1
        else:
            new_val = current_val + 1

        ws[cell_coord] = new_val
        return f"Incremented {cell_coord} in {tab_name} to {new_val} ({event.kpi_field})"

    def save_workbook(self, output_path: Optional[str] = None) -> str:
        """
        Saves the populated workbook to the target path.
        """
        if not output_path:
            repo_root = self.REPO_ROOT
            output_dir = os.path.join(repo_root, "output")
            os.makedirs(output_dir, exist_ok=True)
            timestamp = datetime.now().strftime("%Y%m%d_%H%M%S")
            output_path = os.path.join(output_dir, f"APEX-SOP-001_KPI_Report_{timestamp}.xlsx")

        os.makedirs(os.path.dirname(os.path.abspath(output_path)), exist_ok=True)
        self.wb.save(output_path)
        return output_path


# Backward compatibility alias
HseSheetEngine = UniversalSheetEngine
