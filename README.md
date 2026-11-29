# ⚓ Apex Maritime HSE Intelligence
## Autonomous Multi-Agent Safety Data Intake, SOP Compliance RAG, & Spreadsheet Automation

[![Azure](https://img.shields.io/badge/Azure-Cloud-0078D4?logo=microsoftazure)](https://azure.microsoft.com/)
[![Azure OpenAI](https://img.shields.io/badge/Azure%20OpenAI-RAG-blue?logo=openai)](https://azure.microsoft.com/en-us/products/ai-services/openai-service)
[![ISO 45001](https://img.shields.io/badge/ISO-45001%20%7C%2014001-green)](#)
[![Python](https://img.shields.io/badge/Python-3.11+-3776AB?logo=python)](https://python.org)
[![.NET 10](https://img.shields.io/badge/.NET-10.0-512BD4?logo=dotnet)](https://dotnet.microsoft.com/)
[![License: Apache 2.0](https://img.shields.io/badge/License-Apache%202.0-blue.svg)](LICENSE)

---

## Interface Preview

### Full Pipeline Execution, Formula-Protected Excel Mirror, & SHA-256 Audit Receipt
![Apex Maritime HSE Intelligence Full Dashboard](docs/images/portal-dashboard-full.png)

<details>
<summary><strong>Additional Views: Conversational Chat Interviewer &amp; Shift Context Sign-In</strong></summary>

#### Conversational HSE Intake Interviewer
![Conversational Chat Interviewer](docs/images/portal-chat-interviewer.png)

#### Shipyard Supervisor Shift Context &amp; Trade Binding
![Shipyard Supervisor Shift Context Modal](docs/images/portal-shift-modal.png)

</details>

---

## 🎯 Executive Overview & Operational Context

In modern shipyard engineering, procurement, and construction (EPC) environments, outfitting contractors operate across multi-tiered subcontractor teams in high-risk, tight-quarter compartments.

**Apex Marine EPC Ltd.** coordinates turnkey outfitting for passenger staterooms, public spaces, and technical galleys on cruise vessel **Hull S-1048** (Turku Shipyard cluster, Finland). The core compliance challenge is eliminating manual spreadsheet drudgery while ensuring strict compliance with:
- **Finnish Statutory Standards:** Occupational Safety and Health Act (*Työturvallisuuslaki 738/2002*), Government Decree on Construction Work (*VNa 205/2009*), and weekly TR-safety inspections (*TR-mittaus*).
- **International Governance:** ISO 45001:2018 (Occupational Health & Safety) and ISO 14001:2015 (Environmental Management).
- **Corporate Standard Operating Procedures (`docs/`):**
  - `APEX-SOP-001`: Safety Metric and KPI Reporting Standard
  - `APEX-SOP-002`: Hazard Observation and Root Cause Investigation Procedure
  - `APEX-HSEP-003`: Turnkey Outfitting Project HSE Master Execution Plan

---

## 🏗️ System Architecture

```
┌────────────────────────────────────────────────────────────────────────────────────────┐
│                                 SYSTEM TOPOLOGY                                        │
├────────────────────────────────────────────────────────────────────────────────────────┤
│ 1. Raw Ingestion Substrate                                                             │
│    • PDF Ingestion Service: Parses corporate SOP manuals into 33+ semantic chunks.    │
│    • Spreadsheet Ingestion: Scans monthly Excel workbooks & generates JSON schemas.    │
│                                                                                        │
│ 2. Field Supervisor Web Console (portal/)                                              │
│    • Mobile-responsive field observation intake with instant voice dictation.          │
│    • Pre-commit cell pulse preview & live telemetry economic audit ledger.            │
│                                                                                        │
│ 3. Multi-Agent Compliance Engine (src/)                                                │
│    • Python Engine: Pydantic v2 schemas + openpyxl AST formula preservation.          │
│    • .NET 10 Engine: Microsoft Semantic Kernel + ClosedXML enterprise automation.      │
│    • Statutory RAG: BM25/Vector retrieval against Työturvallisuuslaki & ISO 45001.    │
│                                                                                        │
│ 4. Cloud Infrastructure (infra/)                                                       │
│    • Azure Functions (.NET isolated worker + Python runtime).                          │
│    • Azure AI Search + Azure Blob Storage + Bicep Infrastructure-as-Code.              │
└────────────────────────────────────────────────────────────────────────────────────────┘
```

---

## 🏢 Turnkey Outfitting Ecosystem: Subcontractor Directory

Apex Marine EPC coordinates safety governance and field intake across a roster of specialized maritime trade subcontractors:

| Contractor ID | Subcontractor Organization | Outfitting Specialization | Typical Trade Scope |
| :--- | :--- | :--- | :--- |
| `SUB-01` | **Aura Scaffolding & Access Oy** | Modular scaffolding, mobile access towers | Deck 7–11 perimeter scaffolding |
| `SUB-02` | **Kupittaa Marine HVAC Oy** | Ventilation ducts, fan coils, air balance | Central AC rooms, galley dampers |
| `SUB-03` | **Baltic Marine Electrical Oy** | Cable trays, main switchboards, LED lighting | Main electrical corridors |
| `SUB-04` | **Turku Interior Joinery Oy** | Modular cabin erection, bulkhead panels | Decks 8–10 passenger staterooms |
| `SUB-05` | **Nordic Pipe & Welding Oy** | Blackwater, greywater, chilled water piping | Piping runs, hot work certification |
| `SUB-06` | **Skagerrak Fire Insulation Oy** | A-60 bulkheads, thermal/acoustic wraps | Engine casing insulation |
| `SUB-07` | **Suomi Deck Coatings Oy** | Polyurethane flooring, screeding, tiling | Galley tiling, veranda coatings |
| `SUB-08` | **FinPro Maritime Fire Safety Oy**| Hi-Fog sprinkler lines, smoke dampers | Fire suppression testing |

---

## 🚀 Getting Started

### Prerequisites
- **Python 3.11+**
- **.NET 10 SDK** (for C# high-performance engine)

### 1. Python Environment Setup
```powershell
python -m venv .venv
.\.venv\Scripts\Activate.ps1
pip install -r requirements.txt
```

### 2. Run Automated Test Suites & Safety Audit
```powershell
# Run repository safety, secret, and path hygiene check
python scripts/check_repo_safety.py

# Run Python validation and ingestion tests
python -m pytest tests/ -v

# Run .NET 10 Enterprise HSE test suite
dotnet test tests/dotnet/EnterpriseHse.Tests/EnterpriseHse.Tests.csproj
```

### 3. Run Local .NET 10 CLI Demo (Generates Real Excel Workbooks + SHA-256 Receipts)
```powershell
# Run all 5 evaluation scenarios using Microsoft Agent Framework (MEAI) + ClosedXML
dotnet run --project src/dotnet/EnterpriseHse.Cli/EnterpriseHse.Cli.csproj -- --all

# Or run a single scenario (A..E) with Semantic Kernel 1.x
dotnet run --project src/dotnet/EnterpriseHse.Cli/EnterpriseHse.Cli.csproj -- --engine=sk --scenario=A
```
Generated workbooks and JSON audit receipts are written to `output/` (gitignored).

### 4. Launch Field Supervisor Web Portal (Offline-First Simulator)
```powershell
python -m http.server 8000 --directory portal
# Navigate to http://localhost:8000
```
The portal defaults to **Simulator** mode (zero cloud credentials or billing required) and optionally connects to a local Azure Functions host (`http://localhost:7071/api`) when switched to **Local / Cloud API** mode.

---

## 📜 Repository Hygiene & Compliance
- **Automated Path & Secret Auditing:** Enforced via `scripts/check_repo_safety.py`.
- **Pre-Commit Enforcement:** Configured with `.pre-commit-config.yaml` and `.githooks/pre-commit`.
- **Automated CI/CD:** GitHub Actions workflow in `.github/workflows/ci.yml`.
- **License:** Apache License 2.0. Copyright (c) 2026 Amir Farhadi.
