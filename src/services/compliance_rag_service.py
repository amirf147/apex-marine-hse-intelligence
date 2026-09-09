# SPDX-License-Identifier: Apache-2.0
# Copyright (c) 2026 Amir Farhadi
"""
SOP Compliance RAG and Rule Verification Service for Apex Maritime HSE Intelligence
"""

import json
import os
import re
from typing import Any, Dict, List, Optional, Tuple

from src.models.hse_entities import (
    HierarchyOfControlsEnum,
    IndicatorCategoryEnum,
    RawFieldObservation,
    RiskSeverityEnum,
    ValidatedSafetyEvent,
)


class ComplianceRagService:
    """
    Evaluates field safety observations against Apex Marine SOPs (APEX-SOP-001, APEX-SOP-002, APEX-HSEP-003)
    to produce deterministic clause citations, severity scoring, and Hierarchy of Controls tags.
    """

    SYNTHETIC_INDEX_PATH = os.path.join(
        os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__)))),
        "data",
        "synthetic_extracted",
        "synthetic_sop_index.json",
    )
    DEFAULT_INDEX_PATH = os.path.join(
        os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__)))),
        "data",
        "extracted",
        "sop_chunk_index.json",
    )

    def __init__(self, index_path: Optional[str] = None):
        if index_path:
            self.index_path = index_path
        elif os.path.exists(self.DEFAULT_INDEX_PATH):
            self.index_path = self.DEFAULT_INDEX_PATH
        else:
            self.index_path = self.SYNTHETIC_INDEX_PATH

        self.chunks: List[Dict[str, Any]] = []
        if os.path.exists(self.index_path):
            with open(self.index_path, "r", encoding="utf-8") as f:
                data = json.load(f)
                self.chunks = data.get("chunks", [])

    def query_chunks(self, query: str, limit: int = 3) -> List[Dict[str, Any]]:
        """Finds most relevant SOP chunks using BM25-style keyword matching."""
        terms = set(re.findall(r"\w+", query.lower()))
        scored = []
        for chunk in self.chunks:
            content_lower = chunk["content"].lower()
            title_lower = chunk.get("section_title", "").lower()
            score = sum(3 for t in terms if t in title_lower) + sum(1 for t in terms if t in content_lower)
            if score > 0:
                scored.append((score, chunk))

        scored.sort(key=lambda x: x[0], reverse=True)
        return [item[1] for item in scored[:limit]]

    def classify_observation(
        self,
        observation: RawFieldObservation,
        target_tab: str = "Sub 1",
        year_index: int = 1,
        month_index: int = 1,
    ) -> ValidatedSafetyEvent:
        """
        Deterministically evaluates raw observation narrative against SOP criteria.
        """
        text = observation.raw_text.lower()
        action = observation.immediate_action.lower()

        # Check if using synthetic chunks
        is_synthetic = any("APEX" in c.get("chunk_id", "") for c in self.chunks) if self.chunks else False

        # 1. Determine Event Classification & KPI Field
        if any(w in text for w in ["fatal", "death", "killed"]):
            kpi_field = "fatalities"
            category = IndicatorCategoryEnum.LAGGING
            clause = "APEX-SOP-001 Section 4.7" if is_synthetic else "APEX-SOP-001 Section 4.4.7"
            severity = RiskSeverityEnum.CRITICAL
        elif any(w in text for w in ["lost time", "lti", "fracture", "hospitalized", "days off", "unable to work"]):
            kpi_field = "lost_time_incidents"
            category = IndicatorCategoryEnum.LAGGING
            clause = "APEX-SOP-001 Section 4.4" if is_synthetic else "APEX-SOP-001 Section 4.4.4"
            severity = RiskSeverityEnum.HIGH
        elif any(w in text for w in ["restricted", "light duty", "modified duty", "rwc"]):
            kpi_field = "restricted_work"
            category = IndicatorCategoryEnum.LAGGING
            clause = "APEX-SOP-001 Section 4.3" if is_synthetic else "APEX-SOP-001 Section 4.4.3"
            severity = RiskSeverityEnum.MEDIUM
        elif any(w in text for w in ["medical treatment", "physician", "mti", "clinic doctor", "stitches"]):
            kpi_field = "medical_treatment"
            category = IndicatorCategoryEnum.LAGGING
            clause = "APEX-SOP-001 Section 4.2" if is_synthetic else "APEX-SOP-001 Section 4.4.2"
            severity = RiskSeverityEnum.MEDIUM
        elif any(w in text for w in ["first aid", "bandage", "cleaned minor cut", "minor scratch"]):
            kpi_field = "first_aid"
            category = IndicatorCategoryEnum.LAGGING
            clause = "APEX-SOP-001 Section 4.1" if is_synthetic else "APEX-SOP-001 Section 4.4.1"
            severity = RiskSeverityEnum.LOW
        elif any(w in text for w in ["near miss", "near-miss", "fell down near", "almost struck", "dropped near"]):
            kpi_field = "near_misses"
            category = IndicatorCategoryEnum.LEADING
            clause = "APEX-SOP-002 Section 4.2" if is_synthetic else "APEX-SOP-001 Section 4.3.6"
            severity = RiskSeverityEnum.MEDIUM
        elif any(w in text for w in ["audit", "inspection vendor"]):
            kpi_field = "audits"
            category = IndicatorCategoryEnum.LEADING
            clause = "APEX-SOP-001 Section 3.1" if is_synthetic else "APEX-SOP-001 Section 4.3.1"
            severity = RiskSeverityEnum.LOW
        elif any(w in text for w in ["training", "induction", "tbt", "toolbox"]):
            kpi_field = "safety_info_participants"
            category = IndicatorCategoryEnum.LEADING
            clause = "APEX-SOP-001 Section 3.4" if is_synthetic else "APEX-SOP-001 Section 4.3.4"
            severity = RiskSeverityEnum.LOW
        elif any(w in text for w in ["safety walk", "supervisor walk"]):
            kpi_field = "safety_walks"
            category = IndicatorCategoryEnum.LEADING
            clause = "APEX-SOP-001 Section 3.7" if is_synthetic else "APEX-SOP-001 Section 4.3.7"
            severity = RiskSeverityEnum.LOW
        else:
            # Default proactive observation
            kpi_field = "hazard_observations"
            category = IndicatorCategoryEnum.LEADING
            clause = "APEX-SOP-002 Section 4.1" if is_synthetic else "APEX-SOP-001 Section 4.3.5"
            severity = RiskSeverityEnum.LOW

        # 2. Evaluate Hierarchy of Controls for Immediate Action
        hierarchy = None
        if action:
            if any(w in action for w in ["remove", "eliminate", "disposed", "cleared hazard"]):
                hierarchy = HierarchyOfControlsEnum.ELIMINATION
            elif any(w in action for w in ["replace", "substituted", "swapped"]):
                hierarchy = HierarchyOfControlsEnum.SUBSTITUTION
            elif any(w in action for w in ["guardrail", "netting", "barrier", "ventilation", "scaffolding repair", "interlock", "toe board", "installed"]):
                hierarchy = HierarchyOfControlsEnum.ENGINEERING
            elif any(w in action for w in ["toolbox talk", "procedure", "tbt", "warning sign", "briefed", "permit", "retrained"]):
                hierarchy = HierarchyOfControlsEnum.ADMINISTRATIVE
            elif any(w in action for w in ["harness", "goggles", "gloves", "respirator", "ppe", "helmet", "glasses"]):
                hierarchy = HierarchyOfControlsEnum.PPE

        return ValidatedSafetyEvent(
            event_id=f"EVT-{observation.observation_id}",
            observation_id=observation.observation_id,
            project_name=observation.project_name,
            subcontractor_name=observation.subcontractor_name,
            subcontractor_tab=target_tab,
            year_index=year_index,
            month_index=month_index,
            category=category,
            kpi_field=kpi_field,
            risk_severity=severity,
            hierarchy_level=hierarchy,
            sop_clause_citation=clause,
            iso_standard_reference="ISO 45001:2018",
            audit_notes=f"Validated against {clause}. Action hierarchy: {hierarchy.value if hierarchy else 'None'}.",
        )
