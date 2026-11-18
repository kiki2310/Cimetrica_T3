document.addEventListener("DOMContentLoaded", () => {
    const loginForm = document.getElementById("loginForm");
    const errorBox = document.getElementById("errorBox");
    const errorText = document.getElementById("errorText");

    loginForm.addEventListener("submit", function (event) {
        const user = document.getElementById("usuario").value.trim();
        const pass = document.getElementById("password").value.trim();

        // Validación en el navegador (CU 0 - Flujo alternativo 4.2)
        if (!user || !pass) {
            event.preventDefault();
            errorText.textContent = "⚠️ Credenciales inválidas. Completa todos los campos.";
            errorBox.classList.add("active");
            return;
        }
    });
});