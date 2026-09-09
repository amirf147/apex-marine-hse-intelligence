# SPDX-License-Identifier: Apache-2.0
# Copyright (c) 2026 Amir Farhadi
"""
Pydantic v2 Data Models for Apex Maritime HSE Intelligence Pipeline
"""

from enum import Enum
from typing import Any, Dict, List, Optional
from pydantic import BaseModel, Field, field_validator, model_validator



class HierarchyOfControlsEnum(str, Enum):
    """Hierarchy of Controls defined in Apex Maritime APEX-SOP-002 Section 6.3."""
    ELIMINATION = "Elimination"
    SUBSTITUTION = "Substitution"
    ENGINEERING = "Engineering Controls"
    ADMINISTRATIVE = "Administrative Controls"
    PPE = "Personal Protective Equipment"


class IndicatorCategoryEnum(str, Enum):
    """Indicator categories defined in Apex Maritime APEX-SOP-001."""
    LEADING = "Leading"
    LAGGING = "Lagging"


class RiskSeverityEnum(str, Enum):
    """Risk severity classification from Apex Maritime HSE Indicators Heat Map."""
    LOW = "Low"
    MEDIUM = "Medium"
    HIGH = "High"
    CRITICAL = "Critical"


class LeadingIndicatorRecord(BaseModel):
    """
    Proactive safety indicators reported monthly per subcontractor.
    Reference: Apex Maritime APEX-SOP-001 Section 4.3.
    """
    audits: int = Field(default=0, ge=0, description="HSE audits conducted (internal/vendor) - Sec 4.3.1")
    training_hours: float = Field(default=0.0, ge=0.0, description="HSE training hours (hours * attendees) - Sec 4.3.2")
    jsa_count: int = Field(default=0, ge=0, description="Job Safety Analyses (JSA/JHA) performed - Sec 4.3.3")
    safety_info_participants: int = Field(default=0, ge=0, description="Induction attendees - Sec 4.3.4")
    hazard_observations: int = Field(default=0, ge=0, description="Hazard observations (HO) logged - Sec 4.3.5")
    near_misses: int = Field(default=0, ge=0, description="Near-miss cases (NM) logged - Sec 4.3.6")
    safety_walks: int = Field(default=0, ge=0, description="Formal safety walks conducted - Sec 4.3.7")


class LaggingIndicatorRecord(BaseModel):
    """
    Reactive injury and accident metrics reported monthly per subcontractor.
    Reference: Apex Maritime APEX-SOP-001 Section 4.4.
    """
    first_aid: int = Field(default=0, ge=0, description="First aid cases (FA) - Sec 4.4.1")
    medical_treatment: int = Field(default=0, ge=0, description="Medical treatment injuries (MTI) - Sec 4.4.2")
    restricted_work: int = Field(default=0, ge=0, description="Restricted work cases (RWC) - Sec 4.4.3")
    lost_time_incidents: int = Field(default=0, ge=0, description="Lost time incidents (LTI) - Sec 4.4.4")
    permanent_total_disability: int = Field(default=0, ge=0, description="Permanent Total Disability (PTD) - Sec 4.4.5")
    permanent_partial_disability: int = Field(default=0, ge=0, description="Permanent Partial Disability (PPD) - Sec 4.4.6")
    fatalities: int = Field(default=0, ge=0, description="Fatal accidents - Sec 4.4.7")
    commuting_accidents: int = Field(default=0, ge=0, description="Commuting accidents (outside site hours) - Sec 4.4.8")
    environmental_accidents: int = Field(default=0, ge=0, description="Environmental chemical/oil spills - Sec 4.4.9")
    sick_leave_days: int = Field(default=0, ge=0, description="Days lost from LTIs - Sec 4.4.10")

    @property
    def total_recordable_incidents(self) -> int:
        """
        Total Recordable Incidents (TRI) per OSHA / ISO 45001 standard.
        TRI = Medical Treatment + Restricted Work + LTI + PTD + PPD + Fatalities.
        First Aid is excluded from TRI.
        """
        return (
            self.medical_treatment
            + self.restricted_work
            + self.lost_time_incidents
            + self.permanent_total_disability
            + self.permanent_partial_disability
            + self.fatalities
        )

    @property
    def total_lost_time_cases(self) -> int:
        """
        Total cases resulting in lost workdays.
        """
        return (
            self.lost_time_incidents
            + self.permanent_total_disability
            + self.permanent_partial_disability
            + self.fatalities
        )


class MonthlySubcontractorKpi(BaseModel):
    """
    Consolidated monthly KPI submission for a specific subcontractor.
    Maps directly to an individual Sub tab (Sub 1 through Sub 25) in APEX-SOP-001.
    """
    project_name: str = Field(..., min_length=2, description="Shipyard project name / Hull number")
    subcontractor_name: str = Field(..., min_length=2, description="Subcontractor corporate name")
    subcontractor_tab: str = Field(..., pattern=r"^Sub\s*([1-9]|1[0-9]|2[0-5])$", description="Target sheet name: Sub 1..Sub 25")
    year_index: int = Field(default=1, ge=1, le=3, description="Project year index (1 = Rows 6-17, 2 = Rows 19-30, 3 = Rows 32-43)")
    month_index: int = Field(..., ge=1, le=12, description="Month index (1 = January, 12 = December)")
    working_hours: float = Field(default=0.0, ge=0.0, description="Labor hours worked this month")
    cumulative_hours: float = Field(default=0.0, ge=0.0, description="Total cumulative hours to date")
    leading: LeadingIndicatorRecord = Field(default_factory=LeadingIndicatorRecord)
    lagging: LaggingIndicatorRecord = Field(default_factory=LaggingIndicatorRecord)
    multiplier: int = Field(default=200000, description="Frequency rate multiplier (200,000 or 1,000,000)")

    @property
    def tri_frequency(self) -> float:
        """
        Total Recordable Injury Frequency (TRI FREQ / TRIR).
        Formula: (TRI * Multiplier) / Hours.
        """
        hours = self.cumulative_hours if self.cumulative_hours > 0 else self.working_hours
        if hours <= 0:
            return 0.0
        return round((self.lagging.total_recordable_incidents * self.multiplier) / hours, 2)

    @property
    def lti_frequency(self) -> float:
        """
        Lost Time Injury Frequency (LTI FREQ / LTIF).
        Formula: (LTI Cases * Multiplier) / Hours.
        """
        hours = self.cumulative_hours if self.cumulative_hours > 0 else self.working_hours
        if hours <= 0:
            return 0.0
        return round((self.lagging.total_lost_time_cases * self.multiplier) / hours, 2)

    @property
    def severity_rate(self) -> float:
        """
        Severity Rate.
        Formula: (Lost Days * Multiplier) / Hours.
        """
        hours = self.cumulative_hours if self.cumulative_hours > 0 else self.working_hours
        if hours <= 0:
            return 0.0
        return round((self.lagging.sick_leave_days * self.multiplier) / hours, 2)


class RawFieldObservation(BaseModel):
    """
    Unstructured intake payload submitted by field HSE supervisor.
    """
    observation_id: str = Field(..., description="Unique intake identifier (UUID or hash)")
    timestamp: str = Field(..., description="ISO 8601 observation timestamp")
    project_name: str = Field(..., description="Project name / Hull number")
    subcontractor_name: str = Field(..., description="Subcontractor involved")
    deck_zone: str = Field(default="", description="Deck location (e.g. Deck 4 Aft Galley)")
    raw_text: str = Field(..., min_length=5, description="Raw observation narrative")
    immediate_action: str = Field(default="", description="Immediate remedial action taken on site")
    reported_by: str = Field(default="Field Supervisor", description="Reporter role or department")


class ValidatedSafetyEvent(BaseModel):
    """
    SOP-verified safety classification ready for workbook insertion.
    """
    event_id: str = Field(..., description="Event correlation ID")
    observation_id: str = Field(..., description="Parent observation ID")
    project_name: str = Field(..., description="Project name")
    subcontractor_name: str = Field(..., description="Subcontractor name")
    subcontractor_tab: str = Field(..., description="Target tab: Sub 1..Sub 25")
    year_index: int = Field(default=1, ge=1, le=3)
    month_index: int = Field(..., ge=1, le=12)
    category: IndicatorCategoryEnum = Field(..., description="Leading vs Lagging")
    kpi_field: str = Field(..., description="Field name in LeadingIndicatorRecord or LaggingIndicatorRecord")
    risk_severity: RiskSeverityEnum = Field(default=RiskSeverityEnum.LOW)
    hierarchy_level: Optional[HierarchyOfControlsEnum] = Field(default=None)
    sop_clause_citation: str = Field(..., description="Authoritative SOP clause (e.g. APEX-SOP-001 Section 4.3.5)")
    iso_standard_reference: str = Field(default="ISO 45001:2018", description="Governing ISO standard")
    audit_notes: str = Field(default="", description="Compliance agent reasoning notes")


class SpreadsheetTemplateSchema(BaseModel):
    """
    Declarative mapping schema for arbitrary enterprise HSE spreadsheet workbooks.
    Eliminates hardcoded cell coordinates and tab structures.
    """
    schema_version: str = Field(default="1.0", description="Schema format version")
    template_name: str = Field(..., description="Human-readable template title")
    template_path: str = Field(..., description="Path to workbook template")
    month_row_offset: int = Field(default=6, description="Row index corresponding to January / Month 1")
    sheet_routing_mode: str = Field(default="subcontractor_tabs", description="Routing mode: subcontractor_tabs | single_sheet | custom_tabs")
    sheet_names: List[str] = Field(default_factory=list, description="Available sheet names in workbook")
    column_mapping: Dict[str, str] = Field(default_factory=dict, description="Map of KPI field name to Excel column letter")
    protected_formula_columns: List[str] = Field(default_factory=list, description="Columns containing formulas that must never be overwritten")
    summary_bindings: Dict[str, int] = Field(default_factory=dict, description="Mapping from sheet name to summary sheet row coordinate")


class TenantProfile(BaseModel):
    """
    Organization profile defining regulatory standards, normalization baselines, and active template schema.
    """
    profile_version: str = Field(default="1.0", description="Profile format version")
    organization_id: str = Field(..., description="Unique organization identifier")
    organization_name: str = Field(..., description="Organization corporate name")
    industry_sector: str = Field(default="General Industry", description="Industrial sector")
    work_hours_baseline: float = Field(default=200000.0, ge=1.0, description="Standard normalization work-hours (200k OSHA vs 1M IOGP)")
    governing_standards: List[str] = Field(default_factory=lambda: ["ISO 45001:2018"], description="Governing HSE standards")
    sop_index_path: str = Field(..., description="Path to compiled SOP chunk index JSON")
    template_schema_path: str = Field(..., description="Path to active SpreadsheetTemplateSchema JSON")


class AuditReceipt(BaseModel):
    """
    Cryptographically verifiable audit receipt generated after workbook mutation.
    """
    receipt_id: str = Field(..., description="Unique audit receipt ID")
    timestamp: str = Field(..., description="ISO 8601 generation timestamp")
    organization_id: str = Field(default="enterprise-hse", description="Tenant organization ID")
    event: ValidatedSafetyEvent = Field(..., description="Validated safety event details")
    target_workbook: str = Field(..., description="Output workbook path")
    cell_updated: str = Field(..., description="Exact Excel cell coordinate mutated (e.g. Sub 1!E6)")
    sha256_checksum: str = Field(default="", description="Payload integrity checksum")

