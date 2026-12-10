document.addEventListener("DOMContentLoaded", () => {
  // 1. Mobile Sidebar Toggle
  const menuBtn = document.getElementById("sidebarToggle");
  const sidebar = document.getElementById("portalSidebar");
  if (menuBtn && sidebar) {
    menuBtn.addEventListener("click", () => {
      sidebar.classList.toggle("open");
    });
    document.addEventListener("click", (e) => {
      if (
        sidebar.classList.contains("open") &&
        !sidebar.contains(e.target) &&
        !menuBtn.contains(e.target)
      ) {
        sidebar.classList.remove("open");
      }
    });
  }

  // 2. Modal Close Handlers
  document.querySelectorAll(".modal-backdrop").forEach((backdrop) => {
    backdrop.addEventListener("click", (e) => {
      if (e.target === backdrop) {
        backdrop.classList.remove("open");
      }
    });
  });

  document.querySelectorAll("[data-close-modal]").forEach((btn) => {
    btn.addEventListener("click", () => {
      const modal = btn.closest(".modal-backdrop");
      if (modal) modal.classList.remove("open");
    });
  });

  // 3. Subject Syllabus & Course Outcomes Viewer Modal
  const subjModal = document.getElementById("subjectDetailModal");
  if (subjModal) {
    document.querySelectorAll("[data-view-subject]").forEach((btn) => {
      btn.addEventListener("click", () => {
        const d = btn.dataset;
        document.getElementById("modalSubjTitle").textContent = `${d.code} — ${d.name}`;
        document.getElementById("modalSubjMeta").textContent =
          `Semester ${d.semester}  |  Category: ${d.category}  |  L-T-P: ${d.ltp}  |  Credits: ${d.credits}`;
        document.getElementById("modalSubjSyllabus").textContent = d.syllabus || "No syllabus provided.";

        const coList = document.getElementById("modalSubjCOs");
        coList.innerHTML = "";
        const outcomes = (d.outcomes || "").split("\n").map((s) => s.trim()).filter(Boolean);
        if (outcomes.length === 0) {
          const li = document.createElement("li");
          li.textContent = "No course outcomes listed.";
          coList.appendChild(li);
        } else {
          outcomes.forEach((line) => {
            const li = document.createElement("li");
            li.textContent = line;
            coList.appendChild(li);
          });
        }
        subjModal.classList.add("open");
      });
    });
  }

  // 4. Semester Tab Filtering
  const semTabs = document.querySelectorAll("[data-sem-tab]");
  const semSections = document.querySelectorAll("[data-sem-section]");
  if (semTabs.length && semSections.length) {
    semTabs.forEach((tab) => {
      tab.addEventListener("click", () => {
        const target = tab.dataset.semTab;
        semTabs.forEach((t) => t.classList.remove("active"));
        tab.classList.add("active");
        semSections.forEach((sec) => {
          sec.style.display = target === "all" || sec.dataset.semSection === target ? "" : "none";
        });
      });
    });
  }

  // 5. Dynamic Course -> Branch Dropdown Sync
  document.querySelectorAll("[data-course-select]").forEach((courseSelect) => {
    const targetId = courseSelect.dataset.courseSelect;
    const branchSelect = document.getElementById(targetId);
    if (!branchSelect) return;

    courseSelect.addEventListener("change", async () => {
      const courseId = courseSelect.value;
      const keepAllOption = branchSelect.dataset.hasAllOption === "true";
      try {
        const url = courseId ? `/api/branches?course_id=${encodeURIComponent(courseId)}` : "/api/branches";
        const res = await fetch(url);
        const branches = await res.json();
        branchSelect.innerHTML = "";
        const firstOpt = document.createElement("option");
        firstOpt.value = "";
        firstOpt.textContent = keepAllOption ? "All Branches" : "-- Select Branch --";
        branchSelect.appendChild(firstOpt);

        branches.forEach((b) => {
          const opt = document.createElement("option");
          opt.value = b.id;
          opt.textContent = `${b.name} (${b.code})`;
          branchSelect.appendChild(opt);
        });
      } catch (err) {
        console.error("Failed to load branches:", err);
      }
    });
  });

  // 6. Demo Login Quick-Fill
  document.querySelectorAll("[data-demo-email]").forEach((btn) => {
    btn.addEventListener("click", () => {
      const emailEl = document.getElementById("loginEmail");
      const passEl = document.getElementById("loginPassword");
      if (emailEl && passEl) {
        emailEl.value = btn.dataset.demoEmail;
        passEl.value = btn.dataset.demoPassword;
      }
    });
  });

  // 7. Register Role Field Toggle
  const roleSelect = document.getElementById("registerRole");
  const instFields = document.getElementById("instituteFields");
  if (roleSelect && instFields) {
    const toggleFields = () => {
      const isInst = roleSelect.value === "institute";
      instFields.style.display = isInst ? "block" : "none";
      instFields.querySelectorAll("[data-inst-req]").forEach((inp) => {
        inp.required = isInst;
      });
    };
    roleSelect.addEventListener("change", toggleFields);
    toggleFields();
  }
});

function openModalById(id) {
  const el = document.getElementById(id);
  if (el) el.classList.add("open");
}

function openEditCourseModal(id, code, name, level, years, sems, credits, desc) {
  document.getElementById("editCourseId").value = id;
  document.getElementById("editCourseCode").value = code;
  document.getElementById("editCourseName").value = name;
  document.getElementById("editCourseLevel").value = level;
  document.getElementById("editCourseYears").value = years;
  document.getElementById("editCourseSems").value = sems;
  document.getElementById("editCourseCredits").value = credits;
  document.getElementById("editCourseDesc").value = desc;
  openModalById("editCourseModal");
}

function openEditBranchModal(id, courseId, code, name, desc) {
  document.getElementById("editBranchId").value = id;
  document.getElementById("editBranchCourse").value = courseId;
  document.getElementById("editBranchCode").value = code;
  document.getElementById("editBranchName").value = name;
  document.getElementById("editBranchDesc").value = desc;
  openModalById("editBranchModal");
}

function openEditCurriculumModal(id, title, year, version, status, overview) {
  document.getElementById("editCurrId").value = id;
  document.getElementById("editCurrTitle").value = title;
  document.getElementById("editCurrYear").value = year;
  document.getElementById("editCurrVersion").value = version;
  document.getElementById("editCurrStatus").value = status;
  document.getElementById("editCurrOverview").value = overview;
  openModalById("editCurriculumModal");
}

function openEditSubjectModal(data) {
  document.getElementById("editSubjId").value = data.id;
  document.getElementById("editSubjSemester").value = data.semester;
  document.getElementById("editSubjCode").value = data.code;
  document.getElementById("editSubjName").value = data.name;
  document.getElementById("editSubjCategory").value = data.category;
  document.getElementById("editSubjL").value = data.l;
  document.getElementById("editSubjT").value = data.t;
  document.getElementById("editSubjP").value = data.p;
  document.getElementById("editSubjCredits").value = data.credits;
  document.getElementById("editSubjElective").checked = Boolean(data.elective);
  document.getElementById("editSubjSyllabus").value = data.syllabus;
  document.getElementById("editSubjCOs").value = data.outcomes;
  openModalById("editSubjectModal");
}
