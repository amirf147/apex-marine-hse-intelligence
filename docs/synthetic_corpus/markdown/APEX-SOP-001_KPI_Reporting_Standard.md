<!-- SPDX-License-Identifier: Apache-2.0 -->
<!-- Copyright (c) 2026 Amir Farhadi -->

# APEX-SOP-001: Maritime Occupational Health & Safety KPI and Performance Reporting Standard

> **Document Identifier:** APEX-SOP-001  
> **Revision:** 01.00  
> **Effective Date:** 2026-09-01  
> **Review Cycle:** Annual  
> **Target Entity:** Apex Marine EPC Ltd. (Turku, Finland)  
> **Operational Scope:** Turnkey Outfitting Projects (Vessel Hull S-1048 & Drydock Operations)  
> **Governing Standards:** ISO 45001:2018 (Clause 9.1), Finnish Työturvallisuuslaki 738/2002, OSHA 29 CFR 1904  

---

## 1. Executive Purpose & Governance Scope

Apex Marine EPC Ltd. operates as a turnkey maritime interior and outfitting contractor in high-density shipyard environments. This procedure formalizes the mandatory requirements for recording, calculating, and reporting Health, Safety, and Environmental (HSE) performance metrics across all turnkey project areas and participating trade subcontractors.

Compliance with this standard is contractually binding for all Tier-1 and Tier-2 trade subcontractors operating under Apex Marine EPC site supervision.

---

## 2. Statutory Regulatory Framework

This standard integrates statutory metrics across three governing jurisdictions to satisfy Finnish authorities, international shipowners, and classification societies:

1. **Finnish Statutory Law (*Työturvallisuuslaki 738/2002* & *VnA 205/2009*):** Mandates coordinated safety governance at shared workplaces (*yhteinen työpaikka*), weekly maintenance inspections (*kunnossapitotarkastus*), and statutory accident reporting to the Regional State Administrative Agency (*Aluehallintovirasto*, AVI).
2. **ISO 45001:2018 (Clause 9.1 - Monitoring, Measurement, Analysis and Performance Evaluation):** Establishes structured criteria for leading and lagging indicators to demonstrate continual improvement.
3. **OSHA 29 CFR 1904 / 1915 (Maritime Outfitting):** Establishes normalized recording criteria for Total Recordable Incident Rates (TRIR) on projects delivered to North American shipowners.

---

## 3. Standardized Safety Indicator Taxonomy

All project personnel and subcontractors must categorize field safety records into the following authorized categories:

### 3.1 Leading (Proactive) Indicators

Leading indicators measure proactive interventions designed to identify and eliminate hazards before incidents occur:

| Code | Indicator Name | Operational Definition & Accounting Rules | Verification Evidence |
| :--- | :--- | :--- | :--- |
| **`LEAD-AUD`** | **HSE Audits** | Formal site inspections evaluating subcontractor process compliance against ISO 45001 criteria. | Completed HSE Audit Protocol with non-conformance tracker. |
| **`LEAD-TBT`** | **Toolbox Talks (TBT)** | Pre-shift safety briefings conducted daily by subcontractor foremen before commencing deck work. Minimum 10 minutes. | Signed daily attendance roster with discussed hazard topics. |
| **`LEAD-JSA`** | **Job Safety Analysis (JSA)** | Task-specific risk assessments completed before executing non-routine or high-risk tasks (e.g., hot work, heavy crane lifts). | Approved JSA form signed by Apex Marine Area Safety Officer. |
| **`LEAD-HO`** | **Hazard Observation (HO)** | Documented unsafe act, condition, or procedural violation identified and corrected on deck. | Field Hazard Observation Slip logged in `FIELD_EVENT_REGISTER`. |
| **`LEAD-NM`** | **Near-Miss Report (NM)** | Unplanned event that caused no personal injury or property damage but had realistic potential to do so under altered timing. | Near-Miss Investigation Report with 5-Why root cause analysis. |
| **`LEAD-TR`** | **TR-mittaus Safety Walk** | Weekly standardized inspection of working practices, scaffolding, machinery, fall protection, and housekeeping under *VnA 205/2009*. | Official TR-mittaus scoring rubric calculating TR-indeksi (%). |

### 3.2 Lagging (Reactive) Indicators

Lagging indicators measure physical injury events, lost working capacity, and environmental releases:

| Code | Indicator Name | Classification Threshold & Inclusions | Recordable Status |
| :--- | :--- | :--- | :--- |
| **`LAG-FA`** | **First Aid Case (FA)** | Minor cuts, burns, eye irritations, or bruises treatable on site by certified first aiders without physician intervention. 0 lost workdays. | **Non-Recordable** (Excluded from TRIR/LTIFR). |
| **`LAG-MTI`** | **Medical Treatment Injury (MTI)** | Any injury requiring treatment beyond first aid administered by a licensed physician or paramedic, without absence beyond the event date. | **Recordable** (Included in TRIR; excluded from LTIFR). |
| **`LAG-RWC`** | **Restricted Work Case (RWC)** | Injury where the employee remains on site but is temporarily assigned to modified duties or cannot perform routine core tasks. | **Recordable** (Included in TRIR; excluded from LTIFR). |
| **`LAG-LTI`** | **Lost Time Incident (LTI)** | Workplace injury preventing the worker from resuming normal duties on any scheduled working shift following the date of occurrence. | **Recordable** (Included in both TRIR and LTIFR). |
| **`LAG-DIS`** | **Permanent Disability (PPD/PTD)** | Injury resulting in permanent anatomical loss or irreversible functional impairment. | **Recordable** (Triggers immediate statutory review). |
| **`LAG-FAT`** | **Workplace Fatality** | Death resulting directly from a work-related industrial accident. | **Recordable** (Immediate drydock operational shutdown). |
| **`LAG-ENV`** | **Environmental Spill** | Uncontrolled release of hazardous chemicals, solvent paint, diesel, or glycol exceeding 5 liters to deck, bilges, or seawater. | **Statutory Release** (Logged in Environmental Register). |
| **`LAG-DAY`** | **Lost Workdays** | Cumulative calendar days of physician-certified sick leave directly attributable to workplace LTIs. | **Severity Factor** (Drives Severity Rate calculations). |

---

## 4. Mathematical Rate Calculations & Normalization Formulas

All safety intelligence engines and reporting spreadsheets must implement the exact mathematical expressions below without deviation:

### 4.1 Total Recordable Incident Rate (OSHA TRIR per 200,000 hours)

$$\text{TRIR} = \frac{(\text{MTI} + \text{RWC} + \text{LTI} + \text{Fatalities}) \times 200{,}000}{\text{Total Workforce Exposure Hours Worked}}$$

* **Calculation Baseline:** Standardized to 100 full-time equivalent (FTE) employees working 40 hours per week for 50 weeks per annum.
* **Target Threshold:** Apex Marine EPC Project Target $\text{TRIR} < 0.50$.

### 4.2 Lost Time Injury Frequency Rate (European LTIFR per 1,000,000 hours)

$$\text{LTIFR} = \frac{\text{LTI Count} \times 1{,}000{,}000}{\text{Total Workforce Exposure Hours Worked}}$$

* **Calculation Baseline:** European standard industrial benchmark per one million man-hours worked.
* **Target Threshold:** Apex Marine EPC Project Target $\text{LTIFR} < 0.80$.

### 4.3 Finnish Construction Safety Index (TR-indeksi %)

$$\text{TR-indeksi (\%)} = \frac{\text{Correct Observations}}{\text{Correct Observations} + \text{Incorrect Observations}} \times 100$$

* **Calculation Baseline:** Statutory weekly evaluation covering 6 physical inspection categories under *VnA 205/2009*.
* **Target Threshold:** Apex Marine EPC Project Target $\text{TR-indeksi} \ge 92.0\%$. Any subcontractor score below $85.0\%$ mandates an emergency safety intervention.

### 4.4 Lost Workday Severity Rate (SR per 200,000 hours)

$$\text{Severity Rate} = \frac{\text{Total Lost Workdays} \times 200{,}000}{\text{Total Workforce Exposure Hours Worked}}$$

---

## 5. Monthly Reporting Cadence & Subcontractor Obligations

```
┌─────────────────────────────────────────────────────────────────────────────────────────┐
│                          MONTHLY REPORTING TIMELINE & CUT-OFFS                          │
├────────────────────────────────────────┬────────────────────────────────────────────────┤
│ MILESTONE                              │ STATUTORY DEADLINE                             │
├────────────────────────────────────────┼────────────────────────────────────────────────┤
│ 1. Shift-Level Observation Submission  │ Daily by 18:00 (Logged in FIELD_EVENT_REGISTER)│
│ 2. Subcontractor Monthly Return Cut-off│ 1st Business Day of Month, 12:00 EET           │
│ 3. Automated Validation & Audit Receipt│ 2nd Business Day of Month, 10:00 EET           │
│ 4. Executive Dashboard Approval        │ 3rd Business Day of Month, 16:00 EET           │
│ 5. Yard Authority & Owner Distribution │ 4th Business Day of Month, 12:00 EET           │
└────────────────────────────────────────┴────────────────────────────────────────────────┘
```

1. **Subcontractor Monthly Return (`Tabs SUB-01 to SUB-08`):** Each trade subcontractor foreman must complete their designated monthly worksheet by the 1st business day of each calendar month.
2. **Zero-Manhour Rule:** Subcontractors reporting zero exposure hours without prior written notification of site demobilization will trigger a compliance non-conformance flag.
3. **Formula Protection Mandate:** Subcontractor users must never override formula-protected cells in rows calculating rates or cumulative totals. Any formula modification invalidates the submission.

---

## 6. Document History & Revision Record

| Revision | Effective Date | Author / Title | Description of Change |
| :--- | :--- | :--- | :--- |
| **01.00** | 2026-09-01 | A. Farhadi / Lead Systems Architect | Initial baseline release for Apex Marine EPC turnkey operations. |
