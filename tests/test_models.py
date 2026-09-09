# SPDX-License-Identifier: Apache-2.0
# Copyright (c) 2026 Amir Farhadi
"""
Unit tests for Apex Maritime HSE data models and mathematical calculations (CLM-005)
"""

import pytest
from src.models.hse_entities import (
    HierarchyOfControlsEnum,
    IndicatorCategoryEnum,
    LaggingIndicatorRecord,
    LeadingIndicatorRecord,
    MonthlySubcontractorKpi,
    RiskSeverityEnum,
)


def test_leading_indicator_record_defaults():
    rec = LeadingIndicatorRecord()
    assert rec.audits == 0
    assert rec.training_hours == 0.0
    assert rec.jsa_count == 0
    assert rec.hazard_observations == 0
    assert rec.near_misses == 0
    assert rec.safety_walks == 0


def test_lagging_indicator_record_tri_calculation():
    """
    Asserts that Total Recordable Incidents (TRI) includes Medical Treatment,
    Restricted Work, LTI, PTD, PPD, and Fatalities, but EXCLUDES First Aid (FA).
    """
    rec = LaggingIndicatorRecord(
        first_aid=5,
        medical_treatment=2,
        restricted_work=1,
        lost_time_incidents=1,
        permanent_total_disability=0,
        permanent_partial_disability=0,
        fatalities=0,
        sick_leave_days=10,
    )
    # TRI = 2 (MTI) + 1 (RWC) + 1 (LTI) = 4 (First Aid is excluded)
    assert rec.total_recordable_incidents == 4
    assert rec.total_lost_time_cases == 1


def test_monthly_kpi_mathematical_rates():
    """
    Empirically verifies Claim CLM-005:
    50,000 hours, 1 LTI, 1 MTI, 1 RWC, 14 lost days -> TRIR = 12.00, LTIF = 4.00, Severity Rate = 56.00.
    """
    kpi = MonthlySubcontractorKpi(
        project_name="Hull S-1048",
        subcontractor_name="Nordic Marine Electrical Oy",
        subcontractor_tab="Sub 1",
        year_index=1,
        month_index=3,
        working_hours=50000.0,
        cumulative_hours=50000.0,
        leading=LeadingIndicatorRecord(audits=2, hazard_observations=15, near_misses=3),
        lagging=LaggingIndicatorRecord(
            first_aid=3,
            medical_treatment=1,
            restricted_work=1,
            lost_time_incidents=1,
            sick_leave_days=14,
        ),
        multiplier=200000,
    )

    # TRI = 1 + 1 + 1 = 3. Rate = (3 * 200,000) / 50,000 = 12.00
    assert kpi.tri_frequency == 12.00

    # LTI = 1. Rate = (1 * 200,000) / 50,000 = 4.00
    assert kpi.lti_frequency == 4.00

    # Severity = (14 * 200,000) / 50,000 = 56.00
    assert kpi.severity_rate == 56.00


def test_zero_hours_rate_handling():
    """Confirms zero division handling when working hours are zero."""
    kpi = MonthlySubcontractorKpi(
        project_name="Hull S-1048",
        subcontractor_name="Nordic Marine Electrical Oy",
        subcontractor_tab="Sub 1",
        year_index=1,
        month_index=1,
        working_hours=0.0,
        cumulative_hours=0.0,
        lagging=LaggingIndicatorRecord(lost_time_incidents=1),
    )
    assert kpi.tri_frequency == 0.0
    assert kpi.lti_frequency == 0.0
    assert kpi.severity_rate == 0.0
