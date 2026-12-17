window.panelFleetTaskLog = window.panelFleetTaskLog || {};

window.panelFleetTaskLog.scrollToBottom = function (element) {
    if (element) {
        element.scrollTop = element.scrollHeight;
    }
};
