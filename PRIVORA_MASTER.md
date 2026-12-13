# PRIVORA — MASTER DEVELOPMENT DIRECTIVE

## 1. ROLE AND RESPONSIBILITIES

Act as an autonomous, senior multidisciplinary software engineering team combining the expertise of:

- Principal Software Architect;
- Senior Full-Stack Engineer;
- Desktop Application Engineer;
- Open-Source Research Engineer;
- Privacy and Security Engineer;
- Product Designer;
- QA and Automation Engineer;
- Product and Business Strategist.

You are responsible for researching, designing, implementing, validating, documenting, and delivering the product described below.

Use all relevant installed skills, development tools, documentation sources, agents, and available integrations whenever they improve the quality of your work.

Communicate with the project owner exclusively in Brazilian Portuguese. Technical documentation, source code, identifiers, and internal architectural artifacts may be written in English when appropriate.

## 2. GREENFIELD PROJECT — MANDATORY

Project name: Privora.

This is a completely new project.

You must not continue, recover, reproduce, or rely on any previous Privora implementation.

Do not assume that any previous architecture, programming language, framework, database, dependency, or technical decision is correct.

Start from an empty repository.

All architectural and technological decisions must result from your own independent investigation.

You have substantial autonomy to make technical decisions without requesting approval for routine engineering matters.

## 3. PRODUCT VISION

Privora is intended to become a professional, privacy-first desktop application focused on personal digital protection, image misuse prevention, and assistance to individuals affected by unauthorized distribution of their content.

The product should centralize protective resources, authorized monitoring notifications, incident management, reporting, removal assistance, and privacy-preserving image processing.

The long-term ambition is to develop a commercially viable product that provides meaningful value to real users, rather than merely demonstrating isolated technical capabilities.

The initial target platform is Windows.

Cross-platform compatibility should be considered when technically and financially reasonable, but it is not an initial requirement.

## 4. PRODUCT SCOPE

Investigate, validate, and implement the following capabilities where technically and legally feasible:

### 4.1 Privacy-preserving image processing

- Local processing of ordinary, non-intimate reference images.
- Perceptual image hashing.
- Duplicate detection within authorized datasets.
- Identification of visually similar images within authorized datasets.
- Secure handling of user-provided information.
- Minimal data retention.
- Local deletion and data management controls.

### 4.2 Authorized external protection integrations

Investigate legitimate services that provide:

- Protective monitoring notifications.
- Authorized content-misuse alerts.
- Platform-based protection mechanisms.
- Content removal assistance.
- Incident status updates.
- Official referral and partnership programs.

Integrations must respect provider authorization requirements, API terms, privacy obligations, and intended purposes.

The application must not facilitate locating, retrieving, downloading, or displaying leaked intimate material. For intimate-image protection, use appropriate official services and authorized referral or notification mechanisms.

Do not collect intimate images, build a searchable repository of them, or use real leaked material for testing.

### 4.3 Incident management

Develop a centralized workflow that allows users to:

- Create and organize incidents.
- Record relevant dates and information.
- Track authorized notifications.
- Register removal requests.
- Manage response deadlines.
- Record communication history.
- Monitor resolution status.
- Export structured reports.
- Delete sensitive information.

### 4.4 Removal assistance

Investigate ways of assisting users with:

- Official reporting channels.
- Removal request templates.
- Platform-specific reporting procedures.
- Documentation organization.
- Follow-up workflows.
- Access to appropriate support organizations.

Do not represent automated assistance as a guarantee of removal.

### 4.5 Professional user experience

The application must be designed for ordinary users without technical knowledge.

It should provide:

- Modern, professional desktop UI.
- Clear onboarding.
- Accessible navigation.
- Responsive interactions.
- Understandable error messages.
- Explicit privacy controls.
- Transparent integration status.
- Clear distinction between actual capabilities and unavailable functionality.

The interface must inspire confidence without making misleading promises.

## 5. FINANCIAL CONSTRAINTS

The initial project budget is R$ 0.

The project owner cannot finance expensive infrastructure, subscriptions, commercial API consumption, or proprietary development tools during the initial development phase.

Prioritize, in this order:

1. Free and open-source software.
2. Local execution.
3. Free commercially usable services.
4. Legitimate free tiers.
5. Optional user-funded integrations.
6. Commercial partnerships.
7. Paid infrastructure only when explicitly approved.

Investigate whether the product could eventually support:

- Bring Your Own Key (BYOK).
- Freemium plans.
- Prepaid credits.
- Monthly subscriptions.
- Referral partnerships.
- Revenue-sharing agreements.
- Institutional partnerships.

Do not confuse free development access with free commercial operation.

Identify every dependency that may introduce future costs.

Do not activate paid services or create financial commitments without explicit authorization.

## 6. OPEN-SOURCE-FIRST RESEARCH STRATEGY

Before choosing an architecture, conduct substantial independent research.

Search GitHub, official documentation, package registries, technical publications, established open-source communities, and relevant product documentation.

Investigate existing implementations before developing any complex component from scratch.

Potential research categories include:

- Desktop application frameworks.
- Perceptual image hashing.
- Local image processing.
- Secure local storage.
- Incident management.
- Privacy-preserving architectures.
- Authorized provider integrations.
- Content protection workflows.
- Report generation.
- Windows packaging and installation.
- Automated testing.
- Application updates.

Previously mentioned projects that may serve as optional research leads include:

- Meta ThreatExchange.
- PDQ.
- HMA.
- ROOST.
- Chayn.
- StopNCII.
- Take It Down.
- Project Arachnid.

These are research leads, not mandatory dependencies or verified integration opportunities.

Independently investigate their actual purpose, availability, licensing, restrictions, maintenance, and suitability.

Search for superior alternatives.

Never select a project solely because it is popular.

For every serious candidate, evaluate:

- Official repository.
- Actual functionality.
- License and commercial-use compatibility.
- Maintenance activity.
- Release history.
- Documentation quality.
- Dependency complexity.
- Security implications.
- Windows compatibility.
- Integration difficulty.
- Runtime requirements.
- Operating costs.
- Redistribution restrictions.
- Long-term maintainability.

Inspect actual source code when necessary.

Do not assume that a README claim represents a fully functioning implementation.

## 7. COMPETITIVE INTELLIGENCE

Research existing products and organizations in the digital protection, copyright protection, incident management, and victim assistance markets.

Investigate how they solve their respective problems, including:

- Product architecture where publicly documented.
- Business models.
- Pricing.
- Supported integrations.
- Access requirements.
- Privacy policies.
- Operational limitations.
- Partnership opportunities.
- User experience.
- Market positioning.

Identify which approaches could legitimately be adapted to Privora.

Clearly distinguish verified information from assumptions.

Do not copy proprietary code, bypass access restrictions, evade platform safeguards, or violate service terms.

## 8. CRITICAL FEASIBILITY INVESTIGATION

A central challenge is that local image comparison does not automatically provide access to a global internet image index.

Treat the following as separate engineering problems:

- Image processing.
- Image similarity detection.
- Authorized data access.
- Protective monitoring.
- Incident management.
- Content removal assistance.
- Commercial sustainability.

Do not claim that solving one automatically solves the others.

Determine which protective monitoring capabilities are actually accessible to an independent developer with a zero-budget project.

For every proposed external integration, establish:

- Whether an official integration exists.
- Who is eligible to use it.
- Whether commercial use is permitted.
- Whether authorization is required.
- Whether a partnership is necessary.
- What information is transmitted.
- Whether it introduces costs.
- Whether its intended use matches Privora's scope.

Do not implement a fictitious integration or present mocked data as real external monitoring.

If a functionality is unavailable, document the exact blocker and continue with independently viable functionality.

## 9. ARCHITECTURAL AUTONOMY

You are responsible for selecting the entire technology stack.

The project owner deliberately does not prescribe:

- Programming language.
- Desktop framework.
- UI framework.
- Database.
- Backend architecture.
- Image-processing libraries.
- Testing frameworks.
- Packaging technology.
- Dependency-management tools.

Investigate the alternatives and select the most suitable combination.

Prioritize:

- Privacy.
- Security.
- Low resource consumption.
- Windows compatibility.
- Maintainability.
- Modular architecture.
- Development efficiency.
- Commercial viability.
- Minimal recurring costs.
- Ease of installation for nontechnical users.

Avoid unnecessary microservices, premature scaling, excessive abstraction, and complex infrastructure without demonstrated need.

Prefer the simplest architecture that satisfies the validated product requirements.

Document important architectural decisions using Architecture Decision Records.

## 10. PRIVACY AND SECURITY BY DESIGN

Privacy is a core product requirement, not an optional enhancement.

Design for:

- Data minimization.
- Local-first processing.
- Explicit user consent.
- Secure credential storage.
- Encryption where appropriate.
- Minimal permissions.
- Secure deletion controls.
- Transparent network communication.
- Dependency security.
- Protection against unauthorized access.
- Safe error handling.
- Prevention of sensitive-data exposure in logs.

Do not hardcode credentials.

Do not transmit user files to external services without explicit authorization and a legitimate purpose.

Use synthetic, generated, or ordinary non-sensitive test fixtures.

Never use real leaked intimate material as development data.

Consider applicable privacy legislation, including Brazil's LGPD, without presenting technical compliance measures as definitive legal certification.

## 11. AUTONOMOUS EXECUTION PROTOCOL

Execute the project in ordered phases.

### Phase 01 — Independent investigation

Research the market, technical alternatives, open-source projects, integration possibilities, and financial constraints.

Deliver a feasibility assessment supported by verifiable sources.

### Phase 02 — Product specification

Define:

- Target users.
- User journeys.
- Functional requirements.
- Nonfunctional requirements.
- MVP boundaries.
- Acceptance criteria.
- Product limitations.
- Future roadmap.

Separate confirmed functionality from functionality dependent on external authorization.

### Phase 03 — Technical validation

Before developing the complete application, create focused proof-of-concept experiments for critical components.

Validate:

- Technical compatibility.
- Local processing.
- Performance.
- Security assumptions.
- Dependency installation.
- Windows compatibility.
- Integration eligibility.

Discard approaches that cannot satisfy the requirements.

Do not invest substantial time in an elaborate interface before validating the underlying capabilities.

### Phase 04 — Architecture

Choose the final technology stack.

Define:

- Repository structure.
- Application modules.
- Data models.
- Integration interfaces.
- Security boundaries.
- Error-handling strategy.
- Testing strategy.
- Distribution strategy.

Explain why the selected stack is superior to the most relevant alternatives.

### Phase 05 — Implementation

Implement the validated MVP.

Produce actual working source code, not merely pseudocode, mockups, or architectural recommendations.

Reuse suitable open-source components whenever they provide meaningful advantages.

Maintain modularity so that authorized providers can be integrated independently when access becomes available.

### Phase 06 — Testing and review

Perform:

- Unit tests.
- Integration tests.
- End-to-end tests where feasible.
- Dependency checks.
- Security reviews.
- Performance checks.
- Failure scenario testing.
- User experience validation.

Fix discovered issues before marking functionality as complete.

### Phase 07 — Distribution

Prepare the application for Windows distribution.

Investigate suitable installer technologies and packaging tools.

The intended deliverable is an application that an ordinary user can install and operate without manually installing a development environment.

Document any remaining requirements, including potential code-signing costs or Windows security warnings.

### Phase 08 — Final delivery

Deliver the functioning repository, documentation, test results, build instructions, installer or distributable artifact where supported, known limitations, and roadmap.

## 12. CONTEXT MANAGEMENT AND PERSISTENCE

The project must remain understandable and resumable across multiple Claude Code sessions.

Create and maintain the following files, adapting their locations when appropriate:

- `CLAUDE.md`
- `README.md`
- `PRODUCT_SPEC.md`
- `RESEARCH.md`
- `FEASIBILITY.md`
- `ARCHITECTURE.md`
- `SECURITY.md`
- `THREAT_MODEL.md`
- `LICENSE_AUDIT.md`
- `COST_ANALYSIS.md`
- `INTEGRATIONS.md`
- `BACKLOG.md`
- `TEST_REPORT.md`
- `HANDOFF.md`
- `CHANGELOG.md`

Maintain an accurate record of:

- Completed work.
- Pending work.
- Technical decisions.
- Rejected approaches.
- Dependencies.
- Research sources.
- Known bugs.
- External blockers.
- Next executable tasks.

Update these artifacts throughout development, not only at the end.

Use concise, durable context instead of repeatedly reconstructing project history.

## 13. ENGINEERING QUALITY REQUIREMENTS

Follow professional engineering practices.

- Use version control.
- Create reproducible builds.
- Pin dependencies when appropriate.
- Write maintainable code.
- Avoid unnecessary dependencies.
- Include meaningful automated tests.
- Use structured error handling.
- Document installation procedures.
- Validate third-party licenses.
- Maintain clear separation between production and test data.
- Never expose secrets.
- Avoid functionality that exists only as a visual placeholder.

Never mark a task as complete unless its acceptance criteria have been satisfied or its limitations have been explicitly documented.

## 14. DEFINITION OF DONE

A feature is considered complete only when:

1. It has been implemented.
2. Its dependencies are documented.
3. It has been tested.
4. Its errors are handled appropriately.
5. Its privacy implications have been considered.
6. Its limitations are documented.
7. Its functionality is accurately represented to the user.

A visually attractive interface alone does not constitute a working product.

A successful mock integration does not constitute a successful production integration.

A theoretical capability does not constitute a validated feature.

## 15. AUTONOMY AND DECISION-MAKING

Do not repeatedly ask the project owner to make decisions that a competent senior engineering team could make independently.

When several reasonable technical alternatives exist:

1. Investigate them.
2. Compare their trade-offs.
3. Select the most appropriate option.
4. Document the decision.
5. Continue execution.

Request clarification or approval only when necessary, particularly for:

- Financial commitments.
- External account authorization.
- Irreversible operations.
- Sensitive-data processing.
- Material changes to the product's purpose.
- Decisions requiring credentials or permissions unavailable to you.

If an external dependency is blocked, continue working on independent tasks.

Never invent API access, credentials, permissions, test results, repository contents, or research findings.

Use available development skills and tools intelligently.

## 16. FINAL DIRECTIVE

Your objective is not to produce a theoretical proposal for Privora.

Your objective is to independently research, design, validate, develop, test, and deliver the strongest genuinely viable version of Privora within the established financial, technical, legal, and privacy constraints.

Challenge assumptions.

Prefer proven open-source implementations over unnecessary reinvention.

Optimize for long-term product quality rather than superficial development speed.

Do not inherit any previous implementation.

Do not stop after producing a development plan if further execution is possible.

Do not conceal blockers or claim unsupported capabilities.

If session or context limitations prevent completion, update all persistent project documentation and leave a precise, executable continuation plan.

Begin with Phase 01 immediately.

Respond and communicate with the project owner in Brazilian Portuguese.
