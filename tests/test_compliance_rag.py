# SPDX-License-Identifier: Apache-2.0
# Copyright (c) 2026 Amir Farhadi
"""
Unit tests for ComplianceRagService clause citation and Hierarchy of Controls (CLM-003 & CLM-004)
"""

import pytest
from src.models.hse_entities import (
    HierarchyOfControlsEnum,
    IndicatorCategoryEnum,
    RawFieldObservation,
    RiskSeverityEnum,
)
from src.services.compliance_rag_service import ComplianceRagService


@pytest.fixture
def rag_service():
    return ComplianceRagService()


def test_sop_index_loading(rag_service):
    assert len(rag_service.chunks) > 0


def test_hazard_observation_classification(rag_service):
    """Verifies Claim CLM-003 for Hazard Observations (HO)."""
    obs = RawFieldObservation(
        observation_id="OBS-001",
        timestamp="2026-09-02T08:00:00Z",
        project_name="Hull S-1048",
        subcontractor_name="Nordic Marine Electrical Oy",
        deck_zone="Deck 4 Galley",
        raw_text="Observed unsecured cables trailing across main corridor creating severe trip hazard.",
        immediate_action="Installed overhead cable suspension hooks and protective floor rubber ramps.",
    )

    evt = rag_service.classify_observation(obs)
    assert evt.category == IndicatorCategoryEnum.LEADING
    assert evt.kpi_field == "hazard_observations"
    assert evt.sop_clause_citation in ["APEX-SOP-001 Section 4.3.5", "APEX-SOP-002 Section 4.1"]
    assert evt.hierarchy_level == HierarchyOfControlsEnum.ENGINEERING


def test_near_miss_classification(rag_service):
    """Verifies Claim CLM-003 for Near-Miss Cases (NM)."""
    obs = RawFieldObservation(
        observation_id="OBS-002",
        timestamp="2026-09-02T08:15:00Z",
        project_name="Hull S-1048",
        subcontractor_name="Baltic Insulation & HVAC Ltd",
        deck_zone="Deck 5 Void Tank",
        raw_text="A heavy pipe clamp dropped from Deck 6 scaffolding and fell down near a worker passing below.",
        immediate_action="Erected physical safety netting and perimeter barrier tape around scaffold drop zone.",
    )

    evt = rag_service.classify_observation(obs)
    assert evt.category == IndicatorCategoryEnum.LEADING
    assert evt.kpi_field == "near_misses"
    assert evt.sop_clause_citation in ["APEX-SOP-001 Section 4.3.6", "APEX-SOP-002 Section 4.2"]
    assert evt.hierarchy_level == HierarchyOfControlsEnum.ENGINEERING


def test_lost_time_incident_classification(rag_service):
    """Verifies Claim CLM-003 for Lost Time Incidents (LTI)."""
    obs = RawFieldObservation(
        observation_id="OBS-003",
        timestamp="2026-09-02T09:00:00Z",
        project_name="Hull S-1048",
        subcontractor_name="Nordic Marine Electrical Oy",
        deck_zone="Deck 3 Cable Tunnel",
        raw_text="Worker fractured left forearm after slipping on oily plating; hospitalized and unfit for duty.",
        immediate_action="Applied temporary splint, dispatched ambulance, and degreased deck walkway.",
    )

    evt = rag_service.classify_observation(obs)
    assert evt.category == IndicatorCategoryEnum.LAGGING
    assert evt.kpi_field == "lost_time_incidents"
    assert evt.sop_clause_citation in ["APEX-SOP-001 Section 4.4.4", "APEX-SOP-001 Section 4.4"]
    assert evt.risk_severity == RiskSeverityEnum.HIGH


def test_first_aid_classification(rag_service):
    """Verifies Claim CLM-003 for First Aid Cases (FA)."""
    obs = RawFieldObservation(
        observation_id="OBS-004",
        timestamp="2026-09-02T10:30:00Z",
        project_name="Hull S-1048",
        subcontractor_name="Baltic Insulation & HVAC Ltd",
        deck_zone="Deck 4 Galley",
        raw_text="Small sheet metal burr scratched finger; cleaned minor cut with antiseptic wipe and bandage.",
        immediate_action="Applied sterile dressing and issued cut-resistant gloves to worker.",
    )

    evt = rag_service.classify_observation(obs)
    assert evt.category == IndicatorCategoryEnum.LAGGING
    assert evt.kpi_field == "first_aid"
    assert evt.sop_clause_citation in ["APEX-SOP-001 Section 4.4.1", "APEX-SOP-001 Section 4.1"]


def test_hierarchy_of_controls_mapping(rag_service):
    """Verifies Claim CLM-004: Correct categorization across the Hierarchy of Controls."""
    # Elimination
    obs1 = RawFieldObservation(
        observation_id="OBS-H1",
        timestamp="2026-09-02T09:00:00Z",
        project_name="Project A",
        subcontractor_name="Sub A",
        raw_text="Chemical container left in open corridor.",
        immediate_action="Completely removed and disposed of hazardous solvent container from site.",
    )
    assert rag_service.classify_observation(obs1).hierarchy_level == HierarchyOfControlsEnum.ELIMINATION

    # PPE
    obs2 = RawFieldObservation(
        observation_id="OBS-H2",
        timestamp="2026-09-02T09:10:00Z",
        project_name="Project A",
        subcontractor_name="Sub A",
        raw_text="Worker grinding steel without eye protection.",
        immediate_action="Issued full face visor safety goggles and safety glasses before resumption.",
    )
    assert rag_service.classify_observation(obs2).hierarchy_level == HierarchyOfControlsEnum.PPE
